using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;
using System.Text.Json;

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

public sealed record WeeklyReviewAiRequest
{
    public bool IncludeTradeNotes { get; init; } = true;
    public bool IncludeJournalExcerpts { get; init; } = true;
    public bool IncludeSetupDescriptions { get; init; }
    public bool IncludeMistakeNotes { get; init; } = true;
    public WeeklyReviewAiOutputLanguage OutputLanguage { get; init; } = WeeklyReviewAiOutputLanguage.English;
    public bool ForceNewAnalysis { get; init; }
}

public sealed record WeeklyReviewAiInputPreviewResponse(
    JsonElement StructuredInput,
    int IncludedTradeCount,
    int IncludedTextFieldCount,
    IReadOnlyList<string> ExcludedFields,
    int TruncatedFieldCount,
    int ApproximateUtf8Bytes,
    string AiInputHash,
    string WeeklyReviewInputHash,
    string PromptVersion,
    string PromptHash,
    string OutputSchemaVersion,
    string OutputSchemaHash,
    string Model,
    WeeklyReviewAiOutputLanguage OutputLanguage);

public sealed record WeeklyReviewAiAnalysisSummaryResponse(
    Guid Id,
    Guid WeeklyReviewId,
    Guid AgentRunId,
    WeeklyReviewAiAnalysisStatus Status,
    bool IsCurrent,
    string? OverallAssessment,
    string? ExecutiveSummary,
    string Model,
    string PromptVersion,
    string OutputSchemaVersion,
    WeeklyReviewAiOutputLanguage OutputLanguage,
    int Generation,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int AttemptCount,
    decimal? EstimatedCost,
    string CostCurrency,
    string AiInputHash,
    string? SafeFailureReason,
    string? ErrorCode);

public sealed record WeeklyReviewAiQueueResponse(
    WeeklyReviewAiAnalysisSummaryResponse Analysis,
    bool CreatedNewRun,
    string StatusUrl);

public sealed record WeeklyReviewAiInsightResponse(
    string Title,
    string Observation,
    string EvidenceSummary,
    string Recommendation,
    string Severity,
    string Confidence,
    IReadOnlyList<Guid> SupportingTradeIds);

public sealed record WeeklyReviewAiPriorityResponse(
    int Priority,
    string Title,
    string Action,
    string Rationale,
    string SuccessMeasure,
    IReadOnlyList<Guid> SupportingTradeIds);

public sealed record WeeklyReviewAiAnalysisDetailsResponse(
    WeeklyReviewAiAnalysisSummaryResponse Summary,
    string? MainTheme,
    IReadOnlyList<WeeklyReviewAiInsightResponse> Strengths,
    IReadOnlyList<WeeklyReviewAiInsightResponse> Weaknesses,
    IReadOnlyList<WeeklyReviewAiInsightResponse> BehavioralPatterns,
    IReadOnlyList<WeeklyReviewAiInsightResponse> RuleViolations,
    IReadOnlyList<WeeklyReviewAiInsightResponse> RiskObservations,
    IReadOnlyList<WeeklyReviewAiPriorityResponse> NextWeekPriorities,
    IReadOnlyList<string> DataLimitations,
    string PromptHash,
    string OutputSchemaHash,
    string WeeklyReviewInputHash,
    int? InputTokens,
    int? OutputTokens,
    int? CachedInputTokens,
    int? ReasoningTokens,
    bool WasSemanticRepairUsed,
    string? ProviderResponseId,
    string? ProviderRequestId,
    string? ClientRequestId,
    bool IncludedTradeNotes,
    bool IncludedJournalExcerpts,
    bool IncludedSetupDescriptions,
    bool IncludedMistakeNotes,
    DateTimeOffset? SupersededAt);

public sealed record WeeklyReviewAiStatusResponse(
    Guid AnalysisId,
    WeeklyReviewAiAnalysisStatus Status,
    int AttemptCount,
    int MaxAttempts,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? NextAttemptAt,
    string SafeProgressMessage,
    string? SafeFailureReason,
    string? ErrorCode,
    bool CanRetry,
    bool CanCancel);
