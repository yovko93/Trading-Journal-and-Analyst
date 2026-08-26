using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record IctEngineConfiguration
{
    public const string CurrentVersion = "ict-v1";
    public string Version { get; init; } = CurrentVersion;
    public int SwingLeftBars { get; init; } = 2;
    public int SwingRightBars { get; init; } = 2;
    public int AtrPeriod { get; init; } = 14;
    public decimal DisplacementBodyAtrMultiplier { get; init; } = 1.0m;
    public decimal DisplacementRangeAtrMultiplier { get; init; } = 1.2m;
    public decimal BullishCloseLocationMinimum { get; init; } = 0.70m;
    public decimal BearishCloseLocationMaximum { get; init; } = 0.30m;
    public int LiquidityToleranceTicks { get; init; } = 2;
    public int SweepMinimumTicks { get; init; } = 1;
    public int SweepConfirmationBars { get; init; } = 1;
    public int MinimumFvgTicks { get; init; } = 1;
    public int InverseFvgConfirmationTicks { get; init; }
    public int OrderBlockLookbackBars { get; init; } = 8;
    public int SmtTimeToleranceMinutes { get; init; } = 5;
    public int ReferenceOpenToleranceMinutes { get; init; } = 1;
    public decimal EquilibriumToleranceFraction { get; init; } = 0.01m;
    public decimal OteRetracementMin { get; init; } = 0.62m;
    public decimal OteRetracementMax { get; init; } = 0.79m;
    public decimal OteReference { get; init; } = 0.705m;
    public int MinimumScenarioScore { get; init; } = 8;
    public int ScenarioExpiryBars { get; init; } = 24;
    public int MaximumBarsPerAnalysis { get; init; } = 100_000;
    public int MaximumQueryPageSize { get; init; } = 200;
    public TimeSpan WorkerPollInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan WorkerLeaseDuration { get; init; } = TimeSpan.FromMinutes(5);
    public int MaxWorkerAttempts { get; init; } = 3;

    public void Validate()
    {
        if (Version != CurrentVersion) throw new ArgumentException($"Unsupported ICT configuration version '{Version}'.");
        if (SwingLeftBars < 1 || SwingRightBars < 1 || AtrPeriod < 1 || LiquidityToleranceTicks < 0
            || SweepMinimumTicks < 0 || SweepConfirmationBars < 0 || MinimumFvgTicks < 0
            || SmtTimeToleranceMinutes < 0 || ReferenceOpenToleranceMinutes < 0
            || OrderBlockLookbackBars < 1 || ScenarioExpiryBars < 1 || MaximumBarsPerAnalysis < 1
            || MaximumQueryPageSize is < 1 or > 1000 || MaxWorkerAttempts is < 1 or > 20)
            throw new ArgumentException("ICT integer configuration values are invalid.");
        if (DisplacementBodyAtrMultiplier <= 0 || DisplacementRangeAtrMultiplier <= 0
            || BullishCloseLocationMinimum is <= 0 or > 1 || BearishCloseLocationMaximum is < 0 or >= 1
            || EquilibriumToleranceFraction is < 0 or >= 0.5m || OteRetracementMin is <= 0 or >= 1
            || OteRetracementMax <= OteRetracementMin || OteRetracementMax >= 1
            || OteReference < OteRetracementMin || OteReference > OteRetracementMax)
            throw new ArgumentException("ICT decimal configuration values are invalid.");
    }
}

public sealed record IctAnalysisRequest(
    string Symbol,
    DateTimeOffset From,
    DateTimeOffset To,
    MarketTimeframe BaseTimeframe,
    string ConfigurationVersion,
    bool ForceRecalculate = false);

public sealed record IctAnalysisBar(
    Guid MarketBarId,
    Guid FuturesProductId,
    Guid FuturesContractId,
    string RootSymbol,
    string ContractSymbol,
    MarketTimeframe Timeframe,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    MarketDataQualityStatus QualityStatus,
    DateTimeOffset ProviderUpdatedAt,
    bool HasGapBefore = false,
    bool IsFirstBarAfterRoll = false,
    IReadOnlyList<Guid>? SourceMarketBarIds = null)
{
    public IReadOnlyList<Guid> EvidenceBarIds => SourceMarketBarIds ?? [MarketBarId];
    public decimal Range => High - Low;
    public decimal Body => Math.Abs(Close - Open);
}

public sealed record IctBarEvidence(Guid MarketBarId, IctEvidenceRole Role);

public sealed record IctDetectedFeature(
    string Key,
    string RootSymbol,
    string ContractSymbol,
    IctFeatureType FeatureType,
    MarketTimeframe Timeframe,
    IctDirection Direction,
    DateTimeOffset DetectedAtUtc,
    DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? InvalidatedAtUtc,
    decimal? Price,
    decimal? PriceLow,
    decimal? PriceHigh,
    IctFeatureState State,
    decimal? Strength,
    string AlgorithmCode,
    string AlgorithmVersion,
    IReadOnlyDictionary<string, object?> Evidence,
    IReadOnlyList<IctBarEvidence> BarEvidence,
    IReadOnlyList<(string FeatureKey, string Role)> SourceFeatures);

public sealed record IctDetectedLiquidityPool(
    string Key,
    string SourceFeatureKey,
    string RootSymbol,
    LiquidityType Type,
    IctDirection ExpectedSweepDirection,
    decimal Price,
    DateTimeOffset FormedAtUtc,
    DateTimeOffset? SweptAtUtc,
    int TouchCount);

public sealed record IctDetectedSessionRange(
    string RootSymbol,
    string SessionCode,
    DateOnly TradingDate,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    IReadOnlyList<Guid> SourceBarIds);

public sealed record IctScenarioFactorValue(
    string RuleCode,
    int Weight,
    bool Satisfied,
    IReadOnlyList<string> EvidenceFeatureKeys);

public sealed record IctDetectedScenario(
    string Key,
    string RootSymbol,
    DateTimeOffset EvaluatedAtUtc,
    IctScenarioType Type,
    IctDirection Direction,
    int Score,
    decimal? EntryZoneLow,
    decimal? EntryZoneHigh,
    decimal? InvalidationPrice,
    IctScenarioState State,
    string RuleSetVersion,
    string ModelCode,
    string InvalidationRuleCode,
    string? InvalidationFeatureKey,
    IReadOnlyList<IctScenarioFactorValue> Factors,
    IReadOnlyList<(decimal Price, string FeatureKey)> Objectives,
    IReadOnlyList<(string FeatureKey, string Role)> FeatureReferences);

public sealed record IctDetectedScenarioOutcome(
    string ScenarioKey,
    DateTimeOffset? TriggeredAtUtc,
    DateTimeOffset? FirstTargetHitAtUtc,
    DateTimeOffset? InvalidationHitAtUtc,
    decimal? MaximumFavorableExcursion,
    decimal? MaximumAdverseExcursion,
    IctScenarioOutcomeStatus Status);

public sealed record IctDetectedWarning(
    IctWarningCode Code,
    string Message,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null);

public sealed record IctDetectionResult(
    IReadOnlyList<IctDetectedFeature> Features,
    IReadOnlyList<IctDetectedLiquidityPool> LiquidityPools,
    IReadOnlyList<IctDetectedSessionRange> SessionRanges,
    IReadOnlyList<IctDetectedScenario> Scenarios,
    IReadOnlyList<IctDetectedScenarioOutcome> Outcomes,
    IReadOnlyList<IctDetectedWarning> Warnings);

public sealed record IctAnalysisRunModel(
    Guid Id,
    string RootSymbol,
    Guid? FuturesContractId,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    MarketTimeframe BaseTimeframe,
    string ConfigurationVersion,
    IctAnalysisRunStatus Status,
    string MarketDataInputHash,
    string AnalysisInputHash,
    int FeatureCount,
    int WarningCount,
    int ProcessedBarCount,
    int TotalBarCount,
    bool IsStale,
    DateTimeOffset? StaleSince,
    string? StaleReason,
    string? ErrorCode,
    string? SafeFailureReason,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<IctAnalysisWarningModel> Warnings);

public sealed record IctAnalysisWarningModel(
    IctWarningCode Code,
    string Message,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc);

public sealed record IctFeatureModel(
    Guid Id,
    Guid AnalysisRunId,
    string RootSymbol,
    string ContractSymbol,
    IctFeatureType FeatureType,
    MarketTimeframe Timeframe,
    IctDirection Direction,
    DateTimeOffset DetectedAtUtc,
    DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? InvalidatedAtUtc,
    decimal? Price,
    decimal? PriceLow,
    decimal? PriceHigh,
    IctFeatureState State,
    decimal? Strength,
    string AlgorithmCode,
    string AlgorithmVersion,
    string EvidenceJson,
    IReadOnlyList<IctEvidenceBarModel> EvidenceBars,
    IReadOnlyList<IctSourceFeatureModel> SourceFeatures,
    IReadOnlyList<Guid> ScenarioIds);

public sealed record IctEvidenceBarModel(
    Guid MarketBarId,
    IctEvidenceRole Role,
    string ContractSymbol,
    DateTimeOffset OpenTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close);

public sealed record IctSourceFeatureModel(Guid FeatureId, IctFeatureType FeatureType, string Role);

public sealed record IctPagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record IctScenarioModel(
    Guid Id,
    Guid AnalysisRunId,
    string RootSymbol,
    DateTimeOffset EvaluatedAtUtc,
    IctScenarioType Type,
    IctDirection Direction,
    int Score,
    decimal? EntryZoneLow,
    decimal? EntryZoneHigh,
    decimal? InvalidationPrice,
    IctScenarioState State,
    string RuleSetVersion,
    string ModelCode,
    string InvalidationRuleCode,
    Guid? InvalidationFeatureId,
    string? SessionCode,
    bool HtfAligned,
    bool SmtPresent,
    bool FvgPresent,
    IReadOnlyList<IctScenarioFactorModel> Factors,
    IReadOnlyList<IctScenarioObjectiveModel> Objectives);

public sealed record IctScenarioFactorModel(
    string RuleCode, int Weight, bool Satisfied, IReadOnlyList<Guid> EvidenceFeatureIds);
public sealed record IctScenarioObjectiveModel(int Sequence, decimal Price, Guid SourceFeatureId);

public sealed record IctScenarioPerformanceModel(
    int ScenarioCount,
    int TriggeredCount,
    int TargetReachedCount,
    int InvalidatedCount,
    int AmbiguousCount,
    int NotTriggeredCount,
    decimal? AverageMaximumFavorableExcursion,
    decimal? AverageMaximumAdverseExcursion);

public sealed record IctStructureContext(MarketTimeframe Timeframe, IctStructureState State, Guid? SourceFeatureId);

public sealed record IctMarketContext(
    string RootSymbol,
    DateTimeOffset TimestampUtc,
    string? SessionCode,
    IReadOnlyList<IctStructureContext> Structures,
    IReadOnlyList<IctFeatureModel> ActiveLiquidity,
    IReadOnlyList<IctFeatureModel> RecentSweeps,
    IReadOnlyList<IctFeatureModel> ActiveFairValueGaps,
    IReadOnlyList<IctFeatureModel> ActiveOrderBlocks,
    IctPriceLocation? PriceLocation,
    IReadOnlyList<IctFeatureModel> RecentSmt,
    IReadOnlyList<IctScenarioModel> Scenarios);

public sealed record IctModelDefinition(
    string Code,
    string Name,
    string Version,
    string Description,
    IReadOnlyList<string> RequiredRuleCodes,
    IReadOnlyList<string> OptionalRuleCodes,
    string InvalidationDescription,
    string DiagramMetadata);

public sealed record IctModelMatch(
    IctModelDefinition Model,
    bool IsComplete,
    IReadOnlyList<string> SatisfiedRequiredConditions,
    IReadOnlyList<string> MissingRequiredConditions,
    IReadOnlyList<string> SatisfiedOptionalConditions);

public sealed record IctReplayAnalysisRequest(
    string Symbol,
    DateTimeOffset From,
    DateTimeOffset To,
    MarketTimeframe BaseTimeframe,
    string ConfigurationVersion);

public sealed record IctReplayResult(IctDetectionResult Result, int ProcessedBars);
