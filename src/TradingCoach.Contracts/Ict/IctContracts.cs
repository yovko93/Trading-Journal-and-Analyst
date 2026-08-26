using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.MarketData;

namespace TradingCoach.Contracts.Ict;

public enum IctAnalysisRunStatus { Pending, Running, Completed, CompletedWithWarnings, Failed, Cancelled }
public enum IctDirection { Bullish, Bearish, Neutral }
public enum IctFeatureState { Detected, Confirmed, Mitigated, Invalidated, Expired }
public enum IctFeatureType
{
    SwingHigh, SwingLow, EqualHighs, EqualLows, PreviousDayHigh, PreviousDayLow, PreviousDayOpen,
    PreviousDayClose, PreviousWeekHigh, PreviousWeekLow, PreviousWeekOpen, PreviousWeekClose,
    SessionHigh, SessionLow, MidnightOpen, NewYork0930Open, NewYork1000Open, DailyOpen, WeeklyOpen,
    LiquiditySweep, AsiaHighSweep, AsiaLowSweep, LondonHighSweep, LondonLowSweep,
    PreviousDayHighSweep, PreviousDayLowSweep, PreviousWeekHighSweep, PreviousWeekLowSweep,
    Displacement, FairValueGap, InverseFairValueGap, BreakOfStructure, MarketStructureShift,
    ChangeInStateOfDelivery, OrderBlock, Breaker, DealingRange, Premium, Equilibrium, Discount,
    OteZone, SmtDivergence,
}
public enum IctEvidenceRole { Anchor, Trigger, Confirmation, Boundary, Invalidation, Context }
public enum IctScenarioType { BullishContinuation, BearishContinuation, BullishReversal, BearishReversal, NoTrade }
public enum IctScenarioState { Watching, Eligible, Triggered, Invalidated, Completed, Expired, NoTrade }
public enum IctPriceLocation { Premium, Equilibrium, Discount }
public enum IctStructureState { Bullish, Bearish, Neutral }
public enum IctWarningCode { MarketDataGap, ContractRollBoundary, InsufficientHistory,
    MissingComparableSmtInstrument, UnconfirmedSwing, MissingSessionBars, UnknownHolidaySchedule }

public sealed class RequestIctAnalysis
{
    [Required, StringLength(12)] public required string Symbol { get; init; }
    public DateTimeOffset From { get; init; }
    public DateTimeOffset To { get; init; }
    public MarketTimeframe BaseTimeframe { get; init; } = MarketTimeframe.OneMinute;
    [Required, StringLength(80)] public string ConfigurationVersion { get; init; } = "ict-v1";
    public bool ForceRecalculate { get; init; }
}

public sealed record IctAnalysisRunResponse(Guid Id, string RootSymbol, Guid? FuturesContractId,
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, MarketTimeframe BaseTimeframe,
    string ConfigurationVersion, IctAnalysisRunStatus Status, string MarketDataInputHash,
    string AnalysisInputHash, int FeatureCount, int WarningCount, int ProcessedBarCount,
    int TotalBarCount, bool IsStale, DateTimeOffset? StaleSince, string? StaleReason,
    string? ErrorCode, string? SafeFailureReason, DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt, DateTimeOffset CreatedAt,
    IReadOnlyList<IctAnalysisWarningResponse> Warnings);

public sealed record IctAnalysisWarningResponse(IctWarningCode Code, string Message,
    DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);

public sealed record IctFeatureResponse(Guid Id, Guid AnalysisRunId, string RootSymbol,
    string ContractSymbol, IctFeatureType FeatureType, MarketTimeframe Timeframe,
    IctDirection Direction, DateTimeOffset DetectedAtUtc, DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? InvalidatedAtUtc, decimal? Price, decimal? PriceLow, decimal? PriceHigh,
    IctFeatureState State, decimal? Strength, string AlgorithmCode, string AlgorithmVersion,
    string EvidenceJson, IReadOnlyList<IctEvidenceBarResponse> EvidenceBars,
    IReadOnlyList<IctSourceFeatureResponse> SourceFeatures, IReadOnlyList<Guid> ScenarioIds);

public sealed record IctEvidenceBarResponse(Guid MarketBarId, IctEvidenceRole Role,
    string ContractSymbol, DateTimeOffset OpenTimeUtc, decimal Open, decimal High,
    decimal Low, decimal Close);
public sealed record IctSourceFeatureResponse(Guid FeatureId, IctFeatureType FeatureType, string Role);
public sealed record IctPagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record IctScenarioFactorResponse(string RuleCode, int Weight, bool Satisfied,
    IReadOnlyList<Guid> EvidenceFeatureIds);
public sealed record IctScenarioObjectiveResponse(int Sequence, decimal Price, Guid SourceFeatureId);
public sealed record IctScenarioResponse(Guid Id, Guid AnalysisRunId, string RootSymbol,
    DateTimeOffset EvaluatedAtUtc, IctScenarioType Type, IctDirection Direction, int Score,
    decimal? EntryZoneLow, decimal? EntryZoneHigh, decimal? InvalidationPrice,
    IctScenarioState State, string RuleSetVersion, string ModelCode,
    string InvalidationRuleCode, Guid? InvalidationFeatureId,
    string? SessionCode, bool HtfAligned, bool SmtPresent, bool FvgPresent,
    IReadOnlyList<IctScenarioFactorResponse> Factors,
    IReadOnlyList<IctScenarioObjectiveResponse> Objectives);

public sealed record IctScenarioPerformanceResponse(int ScenarioCount, int TriggeredCount,
    int TargetReachedCount, int InvalidatedCount, int AmbiguousCount, int NotTriggeredCount,
    decimal? AverageMaximumFavorableExcursion, decimal? AverageMaximumAdverseExcursion);

public sealed record IctStructureContextResponse(MarketTimeframe Timeframe,
    IctStructureState State, Guid? SourceFeatureId);
public sealed record IctMarketContextResponse(string RootSymbol, DateTimeOffset TimestampUtc,
    string? SessionCode, IReadOnlyList<IctStructureContextResponse> Structures,
    IReadOnlyList<IctFeatureResponse> ActiveLiquidity, IReadOnlyList<IctFeatureResponse> RecentSweeps,
    IReadOnlyList<IctFeatureResponse> ActiveFairValueGaps, IReadOnlyList<IctFeatureResponse> ActiveOrderBlocks,
    IctPriceLocation? PriceLocation, IReadOnlyList<IctFeatureResponse> RecentSmt,
    IReadOnlyList<IctScenarioResponse> Scenarios);

public sealed record IctModelDefinitionResponse(string Code, string Name, string Version,
    string Description, IReadOnlyList<string> RequiredRuleCodes,
    IReadOnlyList<string> OptionalRuleCodes, string InvalidationDescription,
    string DiagramMetadata);
