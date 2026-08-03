using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.WeeklyReviews;

public sealed record GenerateWeeklyReviewRequest
{
    public DateOnly WeekStartDate { get; init; }

    [Required]
    [StringLength(128)]
    public required string TimeZoneId { get; init; }

    public bool ForceRecalculate { get; init; }
}

public sealed record WeeklyReviewSummaryResponse(
    Guid Id,
    Guid AccountId,
    string AccountName,
    string Currency,
    DateOnly WeekStartDate,
    DateOnly WeekEndDate,
    string TimeZoneId,
    WeeklyReviewStatus Status,
    int TradeCount,
    decimal NetProfitLoss,
    decimal? WinRate,
    decimal? ProfitFactor,
    decimal? Expectancy,
    decimal? AverageRMultiple,
    decimal? MaximumDrawdown,
    decimal? PlanAdherenceRate,
    int? PerformanceScore,
    string CalculationVersion,
    DateTimeOffset? StatisticsCompletedAt,
    bool IsStale = false,
    DateTimeOffset? StaleSince = null,
    string? StaleReason = null);

public sealed record WeeklyReviewTradeResponse(
    Guid Id,
    Guid TradeId,
    DateTimeOffset ClosedAt,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    string? SetupName,
    TradingSession Session,
    bool FollowedTradingPlan,
    decimal NetProfitLoss,
    decimal? RMultiple,
    TraderEmotion? PrimaryEmotion,
    decimal DurationMinutes,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Mistakes = null,
    string? Notes = null,
    bool NotesTruncated = false,
    string? JournalExcerpt = null,
    bool JournalExcerptTruncated = false,
    string? ClassificationNotes = null,
    bool ClassificationNotesTruncated = false);

public sealed record WeeklyReviewBreakdownResponse(
    Guid Id,
    WeeklyBreakdownDimension Dimension,
    string Key,
    string DisplayName,
    int TradeCount,
    int WinningTradeCount,
    int LosingTradeCount,
    int BreakevenTradeCount,
    decimal NetProfitLoss,
    decimal GrossProfit,
    decimal GrossLoss,
    decimal? WinRate,
    decimal? ProfitFactor,
    decimal? Expectancy,
    decimal? AverageNetProfitLoss,
    decimal? AverageRMultiple,
    decimal? PlanAdherenceRate);

public sealed record WeeklyReviewEquityPointResponse(
    Guid Id,
    Guid WeeklyReviewTradeSnapshotId,
    int Sequence,
    DateTimeOffset Timestamp,
    decimal TradeNetProfitLoss,
    decimal CumulativeNetProfitLoss,
    decimal RunningPeak,
    decimal Drawdown,
    decimal? DrawdownPercent);

public sealed record WeeklyReviewFindingResponse(
    Guid Id,
    WeeklyFindingType FindingType,
    FindingSeverity Severity,
    FindingSource Source,
    string Title,
    string Description,
    string? Recommendation,
    IReadOnlyList<Guid> SupportingTradeIds);

public sealed record WeeklyReviewDetailsResponse(
    WeeklyReviewSummaryResponse Summary,
    DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc,
    int WinningTradeCount,
    int LosingTradeCount,
    int BreakevenTradeCount,
    decimal GrossProfit,
    decimal GrossLoss,
    decimal? LossRate,
    decimal? BreakevenRate,
    decimal? AverageWinner,
    decimal? AverageLoser,
    decimal? PayoffRatio,
    decimal? MedianRMultiple,
    decimal? BestRMultiple,
    decimal? WorstRMultiple,
    decimal? MaximumDrawdownPercent,
    decimal? AverageTradeDurationMinutes,
    decimal? MedianTradeDurationMinutes,
    int MaximumWinningStreak,
    int MaximumLosingStreak,
    decimal? LargestWinner,
    decimal? LargestLoser,
    string InputHash,
    string? FailureReason,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<WeeklyReviewBreakdownResponse> Breakdowns,
    IReadOnlyList<WeeklyReviewEquityPointResponse> EquityCurve,
    IReadOnlyList<WeeklyReviewFindingResponse> Findings,
    IReadOnlyList<WeeklyReviewTradeResponse> Trades);

public sealed record WeeklyReviewGenerationResponse(
    WeeklyReviewDetailsResponse Review,
    bool Recalculated);
