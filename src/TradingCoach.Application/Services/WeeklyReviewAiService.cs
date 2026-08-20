using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewAiService(
    ITradingCoachDbContext dbContext,
    IWeeklyReviewAiInputService inputService,
    WeeklyReviewAiRuntimeSettings settings,
    ICurrentUser currentUser,
    IClock clock) : IWeeklyReviewAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<WeeklyReviewAiInputPreview?> PreviewAsync(Guid accountId, Guid reviewId,
        WeeklyReviewAiPrivacyOptions options, CancellationToken cancellationToken) =>
        inputService.PreviewAsync(accountId, reviewId, options, cancellationToken);

    public async Task<QueueWeeklyReviewAiAnalysisResult> QueueAsync(
        QueueWeeklyReviewAiAnalysisCommand command, CancellationToken cancellationToken) =>
        await QueueForUserAsync(UserId(), command, cancellationToken);

    public async Task<QueueWeeklyReviewAiAnalysisResult> QueueForUserAsync(
        Guid userId, QueueWeeklyReviewAiAnalysisCommand command, CancellationToken cancellationToken)
    {
        var preview = await inputService.PreviewForUserAsync(userId, command.TradingAccountId, command.WeeklyReviewId,
            command.PrivacyOptions, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(WeeklyReview), command.WeeklyReviewId);
        if (!settings.Enabled)
            throw new WeeklyReviewAiRequestException("WEEKLY_AI_PROVIDER_DISABLED",
                "Weekly AI reviews are not enabled on this server.", WeeklyReviewAiRequestErrorKind.ServiceUnavailable);
        if (!command.ForceNewAnalysis)
        {
            var equivalent = await dbContext.FindEquivalentWeeklyReviewAiAnalysisAsync(
                command.WeeklyReviewId, preview.AnalysisKey, cancellationToken);
            if (equivalent is not null)
                return new(Map(equivalent), CreatedNewRun: false,
                    IsCompletedEquivalent: equivalent.Status == WeeklyReviewAiAnalysisStatus.Completed);
        }

        var generation = await dbContext.GetNextWeeklyReviewAiGenerationAsync(
            command.WeeklyReviewId, preview.AnalysisKey, cancellationToken);
        var now = clock.UtcNow;
        var run = new AgentRun(settings.Provider, settings.Model, preview.PromptVersion,
            preview.OutputSchemaVersion, preview.AiInputHash, preview.AnalysisKey,
            settings.MaxJobAttempts, now);
        var analysis = new WeeklyReviewAiAnalysis(
            command.WeeklyReviewId,
            run.Id,
            settings.Provider,
            settings.Model,
            preview.PromptVersion,
            preview.PromptHash,
            preview.OutputSchemaVersion,
            preview.OutputSchemaHash,
            preview.WeeklyReviewInputHash,
            preview.AiInputHash,
            preview.AnalysisKey,
            generation,
            preview.StructuredInputJson,
            command.PrivacyOptions.OutputLanguage,
            command.PrivacyOptions.IncludeTradeNotes,
            command.PrivacyOptions.IncludeJournalExcerpts,
            command.PrivacyOptions.IncludeSetupDescriptions,
            command.PrivacyOptions.IncludeMistakeNotes,
            now);
        run.AttachAnalysis(analysis.Id);
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        dbContext.AddWeeklyReviewAiAnalysis(analysis, run);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(Map(analysis), CreatedNewRun: true, IsCompletedEquivalent: false);
    }

    public async Task<PagedResult<WeeklyReviewAiAnalysisSummaryModel>?> ListAsync(
        Guid accountId, Guid reviewId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var review = await dbContext.FindWeeklyReviewAsync(accountId, UserId(), reviewId, false, false, cancellationToken);
        if (review is null) return null;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, count) = await dbContext.ListWeeklyReviewAiAnalysesAsync(
            reviewId, UserId(), page, pageSize, cancellationToken);
        return new(items.Select(Map).ToArray(), page, pageSize, count);
    }

    public async Task<WeeklyReviewAiAnalysisDetailsModel?> GetAsync(
        Guid accountId, Guid reviewId, Guid analysisId, CancellationToken cancellationToken)
    {
        var value = await dbContext.FindWeeklyReviewAiAnalysisAsync(
            accountId, reviewId, analysisId, UserId(), false, cancellationToken);
        return value is null ? null : MapDetails(value);
    }

    public async Task<WeeklyReviewAiStatusModel?> GetStatusAsync(
        Guid accountId, Guid reviewId, Guid analysisId, CancellationToken cancellationToken)
    {
        var value = await dbContext.FindWeeklyReviewAiAnalysisAsync(
            accountId, reviewId, analysisId, UserId(), false, cancellationToken);
        return value is null ? null : MapStatus(value);
    }

    public async Task<WeeklyReviewAiAnalysisSummaryModel?> RetryAsync(
        Guid accountId, Guid reviewId, Guid analysisId, CancellationToken cancellationToken)
    {
        var value = await dbContext.FindWeeklyReviewAiAnalysisAsync(
            accountId, reviewId, analysisId, UserId(), true, cancellationToken);
        if (value is null) return null;
        if (!settings.Enabled)
            throw new WeeklyReviewAiRequestException("WEEKLY_AI_PROVIDER_DISABLED",
                "Weekly AI reviews are not enabled on this server.", WeeklyReviewAiRequestErrorKind.ServiceUnavailable);
        if (value.Status != WeeklyReviewAiAnalysisStatus.Failed)
            throw new WeeklyReviewAiRequestException("AI_ANALYSIS_NOT_FAILED",
                "Only a failed AI analysis may be retried.", WeeklyReviewAiRequestErrorKind.Conflict);
        value.ResetForRetry(clock.UtcNow);
        value.AgentRun!.ResetForExplicitRetry(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(value);
    }

    public async Task<WeeklyReviewAiAnalysisSummaryModel?> CancelAsync(
        Guid accountId, Guid reviewId, Guid analysisId, CancellationToken cancellationToken)
    {
        var value = await dbContext.FindWeeklyReviewAiAnalysisAsync(
            accountId, reviewId, analysisId, UserId(), true, cancellationToken);
        if (value is null) return null;
        if (value.Status != WeeklyReviewAiAnalysisStatus.Pending)
            throw new WeeklyReviewAiRequestException("AI_ANALYSIS_NOT_PENDING",
                "Only a pending AI analysis may be cancelled.", WeeklyReviewAiRequestErrorKind.Conflict);
        value.Cancel(clock.UtcNow);
        value.AgentRun!.CancelPending(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(value);
    }

    internal static WeeklyReviewAiAnalysisSummaryModel Map(WeeklyReviewAiAnalysis value) => new(
        value.Id, value.WeeklyReviewId, value.AgentRunId, value.Status, value.IsCurrent,
        value.OverallAssessment, value.ExecutiveSummary, value.Model, value.PromptVersion,
        value.OutputSchemaVersion, value.OutputLanguage, value.Generation, value.CreatedAt,
        value.StartedAt, value.CompletedAt, value.AgentRun?.AttemptCount ?? 0,
        value.AgentRun?.EstimatedCost, value.AgentRun?.CostCurrency ?? "USD", value.AiInputHash,
        value.SafeFailureReason, value.ErrorCode);

    internal static WeeklyReviewAiStatusModel MapStatus(WeeklyReviewAiAnalysis value)
    {
        var run = value.AgentRun!;
        var message = value.Status switch
        {
            WeeklyReviewAiAnalysisStatus.Pending when run.NextAttemptAt is not null => "Queued for a bounded retry.",
            WeeklyReviewAiAnalysisStatus.Pending => "Queued for processing.",
            WeeklyReviewAiAnalysisStatus.Running => "The Worker is processing the review.",
            WeeklyReviewAiAnalysisStatus.Completed => "AI review completed.",
            WeeklyReviewAiAnalysisStatus.Superseded => "This analysis is historical.",
            WeeklyReviewAiAnalysisStatus.Cancelled => "The queued analysis was cancelled.",
            _ => "AI review failed.",
        };
        return new(value.Id, value.Status, run.AttemptCount, run.MaxAttempts, value.CreatedAt,
            value.StartedAt, run.NextAttemptAt, message, value.SafeFailureReason, value.ErrorCode,
            value.Status == WeeklyReviewAiAnalysisStatus.Failed,
            value.Status == WeeklyReviewAiAnalysisStatus.Pending);
    }

    internal static WeeklyReviewAiAnalysisDetailsModel MapDetails(WeeklyReviewAiAnalysis value)
    {
        WeeklyReviewAiOutput? output = null;
        if (!string.IsNullOrWhiteSpace(value.StructuredOutputJson))
        {
            try { output = JsonSerializer.Deserialize<WeeklyReviewAiOutput>(value.StructuredOutputJson, JsonOptions); }
            catch (JsonException) { }
        }
        output ??= new();
        var run = value.AgentRun;
        return new(Map(value), value.MainTheme, output.Strengths, output.Weaknesses,
            output.BehavioralPatterns, output.RuleViolations, output.RiskObservations,
            output.NextWeekPriorities, output.DataLimitations, value.PromptHash,
            value.OutputSchemaHash, value.WeeklyReviewInputHash, run?.InputTokens, run?.OutputTokens,
            run?.CachedInputTokens, run?.ReasoningTokens, value.WasSemanticRepairUsed,
            value.ProviderResponseId, value.ProviderRequestId, value.ClientRequestId,
            value.IncludedTradeNotes, value.IncludedJournalExcerpts,
            value.IncludedSetupDescriptions, value.IncludedMistakeNotes, value.SupersededAt);
    }

    private Guid UserId() => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();
}
