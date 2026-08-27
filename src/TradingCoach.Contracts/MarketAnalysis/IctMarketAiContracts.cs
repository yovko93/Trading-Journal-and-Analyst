using System.Text.Json;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.MarketAnalysis;

public sealed record IctMarketAiRequest
{
    public DateTimeOffset AsOfUtc { get; init; }
    public WeeklyReviewAiOutputLanguage OutputLanguage { get; init; } = WeeklyReviewAiOutputLanguage.English;
    public bool ForceNewAnalysis { get; init; }
}

public sealed record IctMarketAiSourceResponse(Guid IctAnalysisRunId, string RootSymbol,
    string MarketDataInputHash, string IctAnalysisInputHash);

public sealed record IctMarketAiInputPreviewResponse(DateTimeOffset AsOfUtc,
    IReadOnlyList<IctMarketAiSourceResponse> Sources, string IctConfigurationVersion,
    int FeatureCount, int ScenarioCount, IReadOnlyList<string> DataQualityWarnings,
    JsonElement StructuredInput, string AiInputHash, string AnalysisKey, string PromptVersion,
    string PromptHash, string OutputSchemaVersion, string OutputSchemaHash, string Model,
    WeeklyReviewAiOutputLanguage OutputLanguage, int ApproximateUtf8Bytes);

public sealed record IctMarketAiAnalysisSummaryResponse(Guid Id, Guid AgentRunId,
    DateTimeOffset AsOfUtc, IctMarketAiAnalysisStatus Status, string Model, string PromptVersion,
    string OutputSchemaVersion, WeeklyReviewAiOutputLanguage OutputLanguage, int Generation,
    bool IsCurrent, bool IsStale, DateTimeOffset? StaleSince, string? StaleReason,
    string? NqDecision, string? EsDecision, string? YmDecision, DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, int AttemptCount,
    decimal? EstimatedCost, string CostCurrency, string AiInputHash, string? ErrorCode,
    string? SafeFailureReason);

public sealed record IctMarketAiQueueResponse(IctMarketAiAnalysisSummaryResponse Analysis,
    bool CreatedNewRun, string StatusUrl);

public sealed record IctMarketAiAnalysisDetailsResponse(IctMarketAiAnalysisSummaryResponse Summary,
    IctMarketAiOutputResponse? Output, IReadOnlyList<IctMarketAiSourceResponse> Sources,
    string IctConfigurationVersion, string MarketDataInputHash, string IctAnalysisInputHash,
    string PromptHash, string OutputSchemaHash, int? InputTokens, int? OutputTokens,
    int? CachedInputTokens, int? ReasoningTokens, bool WasSemanticRepairUsed,
    string? ProviderResponseId, string? ProviderRequestId, string? ClientRequestId,
    JsonElement? ValidationSummary);

public sealed record IctMarketAiStatusResponse(Guid AnalysisId, IctMarketAiAnalysisStatus Status,
    int AttemptCount, int MaxAttempts, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt,
    DateTimeOffset? NextAttemptAt, string SafeProgressMessage, string? ErrorCode,
    string? SafeFailureReason, bool CanRetry, bool CanCancel, bool IsStale);

public sealed record IctMarketAiOutputResponse(string SchemaVersion, DateTimeOffset AsOfUtc,
    string MarketCondition, string CrossMarketSummary, IctMarketAiCrossMarketResponse CrossMarket,
    IReadOnlyList<IctMarketAiInstrumentResponse> Instruments, IReadOnlyList<string> GlobalWarnings);
public sealed record IctMarketAiCrossMarketResponse(string OverallAlignment, bool SmtPresent,
    string? SmtDirection, string? LeaderInstrument, string Summary,
    IReadOnlyList<Guid> SupportingFeatureIds, IReadOnlyList<string> Warnings);
public sealed record IctMarketAiInstrumentResponse(string Symbol, string Bias, string Decision,
    string MarketSummary, IctMarketAiLiquidityResponse? DrawOnLiquidity,
    IctMarketAiScenarioResponse? PrimaryScenario, IctMarketAiScenarioResponse? AlternativeScenario,
    IReadOnlyList<Guid> SupportingFeatureIds, IReadOnlyList<Guid> OpposingFeatureIds,
    IReadOnlyList<string> MissingConfirmations, IReadOnlyList<string> NoTradeConditions,
    IReadOnlyList<string> RiskWarnings);
public sealed record IctMarketAiLiquidityResponse(Guid FeatureId, string Type, decimal Price, string Reason);
public sealed record IctMarketAiScenarioResponse(Guid ScenarioId, string ModelCode, string Direction,
    string ScenarioState, int ConfluenceScore, string Thesis, decimal? EntryZoneLow,
    decimal? EntryZoneHigh, decimal? InvalidationPrice,
    IReadOnlyList<IctMarketAiObjectiveResponse> Objectives,
    IReadOnlyList<string> RequiredConditionsAlreadySatisfied,
    IReadOnlyList<string> RequiredConditionsStillMissing, IReadOnlyList<Guid> SupportingFeatureIds);
public sealed record IctMarketAiObjectiveResponse(decimal Price, Guid FeatureId, string Reason);

public sealed record IctMarketAiFeatureEvidenceResponse(Guid FeatureId, string FeatureType,
    string Symbol, string Timeframe, string Direction, DateTimeOffset DetectedAtUtc,
    DateTimeOffset? ConfirmedAtUtc, decimal? Price, decimal? PriceLow, decimal? PriceHigh,
    string State, IReadOnlyList<Guid> SourceFeatureIds);
public sealed record IctMarketAiScenarioEvidenceResponse(Guid ScenarioId, string Symbol,
    DateTimeOffset EvaluatedAtUtc, string Type, string Direction, string State,
    int ConfluenceScore, string ModelCode, decimal? EntryZoneLow, decimal? EntryZoneHigh,
    decimal? InvalidationPrice, IReadOnlyList<IctMarketAiObjectiveEvidenceResponse> Objectives,
    IReadOnlyList<IctMarketAiFactorEvidenceResponse> Factors, IReadOnlyList<Guid> EvidenceFeatureIds,
    string InvalidationRuleCode, Guid? InvalidationFeatureId);
public sealed record IctMarketAiObjectiveEvidenceResponse(decimal Price, Guid FeatureId);
public sealed record IctMarketAiFactorEvidenceResponse(string RuleCode, int Weight, bool Satisfied,
    IReadOnlyList<Guid> EvidenceFeatureIds);
public sealed record IctMarketAiEvidenceResponse(IReadOnlyList<IctMarketAiFeatureEvidenceResponse> Features,
    IReadOnlyList<IctMarketAiScenarioEvidenceResponse> Scenarios);
