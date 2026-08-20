using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public static class WeeklyStatisticsVersions
{
    public const string Current = "weekly-statistics-v1";
}

public sealed record GenerateWeeklyReviewCommand(
    Guid TradingAccountId,
    DateOnly WeekStartDate,
    string TimeZoneId,
    bool ForceRecalculate);

public sealed record WeeklyReviewQuery(
    Guid TradingAccountId,
    DateOnly? FromWeek,
    DateOnly? ToWeek,
    WeeklyReviewStatus? Status,
    int Page,
    int PageSize);

public sealed record WeeklyPeriod(
    DateOnly WeekStartDate,
    DateOnly WeekEndDate,
    string TimeZoneId,
    DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc,
    TimeZoneInfo TimeZone);

public sealed record WeeklyTradeInput(
    Guid TradeId,
    Guid TradingAccountId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    string? SetupName,
    bool FollowedTradingPlan,
    DateTimeOffset OpenedAt,
    DateTimeOffset ClosedAt,
    decimal EnteredQuantity,
    decimal ExitedQuantity,
    decimal? AverageEntryPrice,
    decimal? AverageExitPrice,
    decimal GrossProfitLoss,
    decimal Commission,
    decimal Fees,
    decimal NetProfitLoss,
    decimal? PlannedRiskAmount,
    decimal? RMultiple,
    decimal DurationMinutes,
    TraderEmotion? PrimaryEmotion,
    int? ConfidenceScore,
    int? DisciplineScore,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Mistakes = null,
    string? Notes = null,
    bool NotesTruncated = false,
    string? JournalExcerpt = null,
    bool JournalExcerptTruncated = false,
    string? ClassificationNotes = null,
    bool ClassificationNotesTruncated = false,
    string? SetupDescription = null,
    bool SetupDescriptionTruncated = false);

public sealed record WeeklyStatisticsContext(
    TimeZoneInfo TimeZone,
    decimal? BalanceBaseline = null);

public sealed record WeeklyStatisticsResult(
    int TradeCount,
    int WinningTradeCount,
    int LosingTradeCount,
    int BreakevenTradeCount,
    decimal GrossProfit,
    decimal GrossLoss,
    decimal NetProfitLoss,
    decimal? WinRate,
    decimal? LossRate,
    decimal? BreakevenRate,
    decimal? AverageWinner,
    decimal? AverageLoser,
    decimal? PayoffRatio,
    decimal? ProfitFactor,
    decimal? Expectancy,
    decimal? AverageRMultiple,
    decimal? MedianRMultiple,
    decimal? BestRMultiple,
    decimal? WorstRMultiple,
    decimal? MaximumDrawdown,
    decimal? MaximumDrawdownPercent,
    decimal? AverageTradeDurationMinutes,
    decimal? MedianTradeDurationMinutes,
    decimal? PlanAdherenceRate,
    int MaximumWinningStreak,
    int MaximumLosingStreak,
    decimal? LargestWinner,
    decimal? LargestLoser,
    IReadOnlyList<string> Warnings);

public sealed record WeeklyEquityPointData(
    Guid TradeId,
    int Sequence,
    DateTimeOffset Timestamp,
    decimal TradeNetProfitLoss,
    decimal CumulativeNetProfitLoss,
    decimal RunningPeak,
    decimal Drawdown,
    decimal? DrawdownPercent);

public sealed record WeeklyReviewBreakdownData(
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
    decimal? PlanAdherenceRate,
    IReadOnlyList<Guid> TradeIds);

public sealed record DetectedWeeklyPattern(
    WeeklyFindingType FindingType,
    FindingSeverity Severity,
    string Title,
    string Description,
    string? Recommendation,
    IReadOnlyList<Guid> SupportingTradeIds);

public sealed record WeeklyPatternThresholds(
    int MinimumGeneralTrades = 3,
    int MinimumSetupTrades = 3,
    int MinimumTimingTrades = 3,
    decimal MaterialityAmount = 25m,
    decimal LossConcentrationRate = 0.5m,
    int ExcessiveDailyTradeCount = 6,
    int LosingStreakThreshold = 3);

public sealed record WeeklyReviewSummaryModel(
    Guid Id,
    Guid TradingAccountId,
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

public sealed record WeeklyReviewTradeSnapshotModel(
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
    bool ClassificationNotesTruncated = false,
    string? SetupDescription = null,
    bool SetupDescriptionTruncated = false);

public sealed record WeeklyReviewBreakdownModel(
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

public sealed record WeeklyReviewEquityPointModel(
    Guid Id,
    Guid WeeklyReviewTradeSnapshotId,
    int Sequence,
    DateTimeOffset Timestamp,
    decimal TradeNetProfitLoss,
    decimal CumulativeNetProfitLoss,
    decimal RunningPeak,
    decimal Drawdown,
    decimal? DrawdownPercent);

public sealed record WeeklyReviewFindingModel(
    Guid Id,
    WeeklyFindingType FindingType,
    FindingSeverity Severity,
    FindingSource Source,
    string Title,
    string Description,
    string? Recommendation,
    IReadOnlyList<Guid> SupportingTradeIds);

public sealed record WeeklyReviewDetailsModel(
    WeeklyReviewSummaryModel Summary,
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
    IReadOnlyList<WeeklyReviewBreakdownModel> Breakdowns,
    IReadOnlyList<WeeklyReviewEquityPointModel> EquityCurve,
    IReadOnlyList<WeeklyReviewFindingModel> Findings,
    IReadOnlyList<WeeklyReviewTradeSnapshotModel> Trades);

public sealed record WeeklyReviewGenerationResult(
    WeeklyReviewDetailsModel Review,
    bool Created,
    bool Recalculated);

public sealed record WeeklyReviewAiInput(
    Guid TradingAccountId,
    string AccountName,
    string Currency,
    DateOnly WeekStartDate,
    DateOnly WeekEndDate,
    string TimeZoneId,
    DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc,
    WeeklyReviewSummaryModel Summary,
    IReadOnlyList<WeeklyReviewBreakdownModel> Breakdowns,
    IReadOnlyList<WeeklyReviewTradeSnapshotModel> Trades,
    IReadOnlyList<WeeklyReviewFindingModel> DeterministicFindings,
    string CalculationVersion,
    string InputHash);
