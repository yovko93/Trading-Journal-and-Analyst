using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class AiOperationsTelemetryService(
    ITradingCoachDbContext dbContext, ICurrentUser currentUser) : IAiOperationsTelemetryService
{
    public async Task<AiUsageTelemetryModel> GetAsync(AiUsageQuery query, CancellationToken cancellationToken)
    {
        if (query.To < query.From || query.To.DayNumber - query.From.DayNumber > 366)
            throw new DomainValidationException("AI usage range must be ordered and no longer than 366 days.");
        var from = new DateTimeOffset(query.From.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(query.To.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var values = await dbContext.ListWeeklyReviewAiAnalysesForUserAsync(UserId(), from, to, cancellationToken);
        var marketValues = await dbContext.ListIctMarketAiAnalysesForUserAsync(UserId(), from, to, cancellationToken);
        var telemetry = values.Select(value => new TelemetryValue(value.Model, value.CreatedAt,
                value.StartedAt, value.CompletedAt, value.AgentRun, value.WasSemanticRepairUsed,
                value.Status is WeeklyReviewAiAnalysisStatus.Completed or WeeklyReviewAiAnalysisStatus.Superseded,
                value.Status == WeeklyReviewAiAnalysisStatus.Failed, value.ErrorCategory))
            .Concat(marketValues.Select(value => new TelemetryValue(value.Model, value.CreatedAt,
                value.StartedAt, value.CompletedAt, value.AgentRun, value.WasSemanticRepairUsed,
                value.Status is IctMarketAiAnalysisStatus.Completed or IctMarketAiAnalysisStatus.Superseded,
                value.Status == IctMarketAiAnalysisStatus.Failed, value.ErrorCategory))).ToArray();
        var completed = telemetry.Where(value => value.Completed).ToArray();
        var failed = telemetry.Where(value => value.Failed).ToArray();
        var costed = completed.Where(value => value.Run?.EstimatedCost is not null).ToArray();
        var durations = completed.Where(value => value.StartedAt is not null && value.CompletedAt is not null)
            .Select(value => (value.CompletedAt!.Value - value.StartedAt!.Value).TotalSeconds).ToArray();
        return new(query.From, query.To, telemetry.Length, completed.Length, failed.Length,
            Rate(completed.Length, telemetry.Length), Rate(telemetry.Count(value => value.Run?.AttemptCount > 1), telemetry.Length),
            Rate(completed.Count(value => value.WasSemanticRepairUsed), completed.Length),
            telemetry.Sum(value => value.Run?.InputTokens ?? 0), telemetry.Sum(value => value.Run?.OutputTokens ?? 0),
            telemetry.Sum(value => value.Run?.CachedInputTokens ?? 0),
            completed.Length == 0 || costed.Length != completed.Length
                ? null : costed.Sum(value => value.Run!.EstimatedCost!.Value),
            durations.Length == 0 ? null : decimal.Round((decimal)durations.Average(), 2),
            telemetry.GroupBy(value => DateOnly.FromDateTime(value.CreatedAt.UtcDateTime)).Select(group =>
                new AiUsageDayModel(group.Key, group.Count(), group.Sum(value => value.Run?.InputTokens ?? 0),
                    group.Sum(value => value.Run?.OutputTokens ?? 0), SumCost(group))).OrderBy(value => value.Date).ToArray(),
            telemetry.GroupBy(value => value.Model).Select(group => Group(group.Key, group)).OrderByDescending(value => value.Analyses).ToArray(),
            failed.GroupBy(value => value.ErrorCategory ?? "Unknown").Select(group => Group(group.Key, group))
                .OrderByDescending(value => value.Failed).ToArray());
    }

    private static AiUsageGroupModel Group(string key, IEnumerable<TelemetryValue> source)
    {
        var values = source.ToArray();
        return new(key, values.Length, values.Count(value => value.Failed),
            values.Sum(value => value.Run?.InputTokens ?? 0), values.Sum(value => value.Run?.OutputTokens ?? 0),
            SumCost(values));
    }
    private static decimal? SumCost(IEnumerable<TelemetryValue> values)
    {
        var completed = values.Where(value => value.Completed).ToArray();
        var costs = completed.Select(value => value.Run?.EstimatedCost)
            .Where(value => value is not null).ToArray();
        return completed.Length == 0 || costs.Length != completed.Length
            ? null : costs.Sum(value => value!.Value);
    }
    private static decimal Rate(int numerator, int denominator) => denominator == 0 ? 0m
        : decimal.Round((decimal)numerator / denominator, 4, MidpointRounding.AwayFromZero);
    private Guid UserId() => currentUser.IsAuthenticated ? currentUser.UserId : throw new UnauthenticatedUserException();
    private sealed record TelemetryValue(string Model, DateTimeOffset CreatedAt,
        DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
        TradingCoach.Domain.Entities.AgentRun? Run, bool WasSemanticRepairUsed,
        bool Completed, bool Failed, string? ErrorCategory);
}
