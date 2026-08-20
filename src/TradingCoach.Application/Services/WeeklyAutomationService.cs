using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyAutomationService(
    ITradingCoachDbContext dbContext,
    IWeeklyScheduleCalculator calculator,
    ICurrentUser currentUser,
    IClock clock,
    AutomationRuntimeSettings runtimeSettings) : IWeeklyAutomationService
{
    public async Task<WeeklyAutomationSettingsModel> GetSettingsAsync(CancellationToken cancellationToken) =>
        Map(await GetOrCreateAsync(cancellationToken));

    public async Task<WeeklyAutomationSettingsModel> UpdateSettingsAsync(
        UpdateWeeklyAutomationSettingsCommand command, CancellationToken cancellationToken)
    {
        var userId = UserId();
        var accounts = await dbContext.ListTradingAccountsAsync(userId, cancellationToken);
        var selectedIds = command.TradingAccountIds.Distinct().ToArray();
        if (selectedIds.Length > 100)
            throw new DomainValidationException("No more than 100 automation accounts may be selected.");
        var missingAccountId = selectedIds.FirstOrDefault(id => accounts.All(account => account.Id != id));
        if (missingAccountId != Guid.Empty)
            throw new EntityNotFoundException(nameof(TradingAccount), missingAccountId);
        if (selectedIds.Any(id => accounts.Any(account => account.Id == id && !account.IsActive)))
            throw new DomainValidationException("Automation accounts must be active and owned by the current user.");
        if (command.IsEnabled && !command.GenerateStatistics)
            throw new DomainValidationException("Weekly statistics must be enabled when automation is enabled.");
        if (command.IsEnabled && selectedIds.Length == 0)
            throw new DomainValidationException("Select at least one active trading account before enabling automation.");

        var settings = await GetOrCreateAsync(cancellationToken);
        settings.Update(command.IsEnabled, command.TimeZoneId, command.RunDay, command.RunTimeLocal,
            command.GenerateStatistics, command.GenerateAiAnalysis, command.AiOutputLanguage,
            command.IncludeTradeNotes, command.IncludeJournalExcerpts, command.IncludeSetupDescriptions,
            command.IncludeMistakeNotes, command.SendInAppNotification, command.SendEmailNotification,
            command.MonthlyAiBudgetEnabled, command.MonthlyAiBudgetUsd,
            command.MaxAutomaticAiAnalysesPerDay, clock.UtcNow);
        _ = calculator.GetNextOccurrence(settings, clock.UtcNow); // Validates IANA zone and schedule.
        settings.ReplaceAccounts(selectedIds, clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(settings);
    }

    public async Task<WeeklyScheduleOccurrence> GetNextRunAsync(CancellationToken cancellationToken) =>
        calculator.GetNextOccurrence(await GetOrCreateAsync(cancellationToken), clock.UtcNow);

    public async Task<PagedResult<WeeklyAutomationRunModel>> GetHistoryAsync(
        int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, count) = await dbContext.ListWeeklyAutomationRunsAsync(
            UserId(), page, pageSize, cancellationToken);
        return new(items.Select(Map).ToArray(), page, pageSize, count);
    }

    public async Task<WeeklyAutomationRunModel?> GetRunAsync(Guid runId,
        CancellationToken cancellationToken)
    {
        var run = await dbContext.FindWeeklyAutomationRunAsync(runId, UserId(), false, cancellationToken);
        return run is null ? null : Map(run);
    }

    public async Task<WeeklyAutomationRunModel?> RetryAsync(Guid runId,
        CancellationToken cancellationToken)
    {
        var run = await dbContext.FindWeeklyAutomationRunAsync(runId, UserId(), true, cancellationToken);
        if (run is null) return null;
        run.ResetIncompleteStage(clock.UtcNow);
        var payload = System.Text.Json.JsonSerializer.Serialize(new GenerateWeeklyReviewJobPayload(run.Id));
        var key = ScheduleKey.Create("weekly-retry", run.UserId, run.Id, clock.UtcNow.UtcTicks);
        dbContext.AddScheduledJob(new(run.UserId, TradingCoach.Domain.Enums.ScheduledJobType.GenerateWeeklyReview,
            key, clock.UtcNow, payload, runtimeSettings.MaxJobAttempts, clock.UtcNow));
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(run);
    }

    private async Task<WeeklyReviewAutomationSettings> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        var userId = UserId();
        var settings = await dbContext.FindWeeklyReviewAutomationSettingsAsync(userId, true, cancellationToken);
        if (settings is not null) return settings;
        settings = new(userId, clock.UtcNow);
        dbContext.AddWeeklyReviewAutomationSettings(settings);
        await dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private Guid UserId() => currentUser.IsAuthenticated ? currentUser.UserId : throw new UnauthenticatedUserException();

    internal static WeeklyAutomationSettingsModel Map(WeeklyReviewAutomationSettings value) => new(
        value.Id, value.IsEnabled, value.TimeZoneId, value.RunDay, value.RunTimeLocal,
        value.GenerateStatistics, value.GenerateAiAnalysis, value.AiOutputLanguage,
        value.IncludeTradeNotes, value.IncludeJournalExcerpts, value.IncludeSetupDescriptions,
        value.IncludeMistakeNotes, value.SendInAppNotification, value.SendEmailNotification,
        value.MonthlyAiBudgetEnabled, value.MonthlyAiBudgetUsd, value.MaxAutomaticAiAnalysesPerDay,
        value.Accounts.Where(account => account.IsEnabled).Select(account => account.TradingAccountId).Order().ToArray(),
        value.LastScheduledAt, value.LastSuccessfulRunAt, value.LastFailedRunAt, value.CreatedAt, value.UpdatedAt);

    internal static WeeklyAutomationRunModel Map(WeeklyAutomationRun value) => new(
        value.Id, value.TradingAccountId, value.TradingAccount?.Name ?? string.Empty,
        value.WeekStartDate, value.WeekEndDate, value.TimeZoneId, value.Status,
        value.WeeklyReviewId, value.WeeklyReviewAiAnalysisId, value.StatisticsRequested,
        value.AiRequested, value.StatisticsCompleted, value.AiCompleted, value.ScheduledFor,
        value.StartedAt, value.CompletedAt, value.ErrorCode, value.SafeFailureReason);
}

internal static class ScheduleKey
{
    public static string Create(params object[] values)
    {
        var canonical = string.Join('|', values.Select(value => Convert.ToString(value,
            System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
}
