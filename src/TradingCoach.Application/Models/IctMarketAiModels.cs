using System.Text.Json.Serialization;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record IctMarketAiRuntimeSettings(
    bool Enabled,
    bool MarketDataAiUseApproved,
    string Provider,
    string Model,
    string ReasoningEffort,
    int MaxOutputTokens,
    bool Store,
    string PromptVersion,
    string OutputSchemaVersion,
    TimeSpan PollInterval,
    TimeSpan LeaseDuration,
    int MaxJobAttempts,
    int MaxSemanticRepairAttempts,
    int MaximumFeaturesPerInstrument,
    int MaximumScenariosPerInstrument);

public sealed record IctMarketAiPromptAsset(
    string PromptVersion,
    string SystemPrompt,
    string Instructions,
    string PromptHash,
    string OutputSchemaVersion,
    string OutputSchemaJson,
    string OutputSchemaHash);

public sealed record IctDailyMarketAnalysisInput
{
    public required DateTimeOffset AsOfUtc { get; init; }
    public required IctAiMarketContextInput Nq { get; init; }
    public required IctAiMarketContextInput Es { get; init; }
    public required IctAiMarketContextInput Ym { get; init; }
    public required IctAiCrossMarketContextInput CrossMarket { get; init; }
    public required string IctConfigurationVersion { get; init; }
    public required bool NqDataComplete { get; init; }
    public required bool EsDataComplete { get; init; }
    public required bool YmDataComplete { get; init; }
    public required bool HasCriticalDataGap { get; init; }
    public required bool HasRollAmbiguity { get; init; }
    public required bool HasIncompleteSession { get; init; }
}

public sealed record IctAiMarketContextInput
{
    public required Guid SourceIctAnalysisRunId { get; init; }
    public required string RootSymbol { get; init; }
    public required string AnalyticalContract { get; init; }
    public required DateOnly TradingDate { get; init; }
    public required DateTimeOffset AsOfUtc { get; init; }
    public required string Session { get; init; }
    public decimal? CurrentPrice { get; init; }
    public required IReadOnlyList<IctAiStructureEvidence> Structures { get; init; }
    public required IReadOnlyList<IctAiFeatureEvidence> Features { get; init; }
    public required IReadOnlyList<IctAiScenarioEvidence> Scenarios { get; init; }
    public required IReadOnlyList<IctAiDataWarning> Warnings { get; init; }
    public required bool DataComplete { get; init; }
}

public sealed record IctAiStructureEvidence(string Timeframe, string Direction, Guid FeatureId);

public sealed record IctAiFeatureEvidence
{
    public required Guid FeatureId { get; init; }
    public required string FeatureType { get; init; }
    public required string Symbol { get; init; }
    public required string Timeframe { get; init; }
    public required string Direction { get; init; }
    public required DateTimeOffset DetectedAtUtc { get; init; }
    public DateTimeOffset? ConfirmedAtUtc { get; init; }
    public decimal? Price { get; init; }
    public decimal? PriceLow { get; init; }
    public decimal? PriceHigh { get; init; }
    public required string State { get; init; }
    public required IReadOnlyList<Guid> SourceFeatureIds { get; init; }
}

public sealed record IctAiScenarioEvidence
{
    public required Guid ScenarioId { get; init; }
    public required string Symbol { get; init; }
    public required DateTimeOffset EvaluatedAtUtc { get; init; }
    public required string Type { get; init; }
    public required string Direction { get; init; }
    public required string State { get; init; }
    public required int ConfluenceScore { get; init; }
    public required string ModelCode { get; init; }
    public decimal? EntryZoneLow { get; init; }
    public decimal? EntryZoneHigh { get; init; }
    public decimal? InvalidationPrice { get; init; }
    public required IReadOnlyList<IctAiScenarioObjectiveEvidence> Objectives { get; init; }
    public required IReadOnlyList<IctAiScenarioFactorEvidence> Factors { get; init; }
    public required IReadOnlyList<Guid> EvidenceFeatureIds { get; init; }
    public required string InvalidationRuleCode { get; init; }
    public Guid? InvalidationFeatureId { get; init; }
}

public sealed record IctAiScenarioObjectiveEvidence(decimal Price, Guid FeatureId);
public sealed record IctAiScenarioFactorEvidence(string RuleCode, int Weight, bool Satisfied,
    IReadOnlyList<Guid> EvidenceFeatureIds);
public sealed record IctAiDataWarning(string Code, string Message, DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc);

public sealed record IctAiCrossMarketContextInput
{
    public required string OverallHtfAlignment { get; init; }
    public required IReadOnlyList<IctAiSmtEvidence> RecentSmt { get; init; }
    public required IReadOnlyList<Guid> ComparableStructuralReferenceIds { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
}

public sealed record IctAiSmtEvidence(Guid FeatureId, string Direction, string LeaderInstrument,
    IReadOnlyList<string> NonConfirmingInstruments, IReadOnlyList<Guid> SourceFeatureIds);

public sealed record IctMarketAiSourcePreview(Guid IctAnalysisRunId, string RootSymbol,
    string MarketDataInputHash, string IctAnalysisInputHash);

public sealed record IctMarketAiInputPreview(
    DateTimeOffset AsOfUtc,
    IReadOnlyList<IctMarketAiSourcePreview> Sources,
    string IctConfigurationVersion,
    int FeatureCount,
    int ScenarioCount,
    IReadOnlyList<string> DataQualityWarnings,
    string StructuredInputJson,
    string AiInputHash,
    string AnalysisKey,
    string PromptVersion,
    string PromptHash,
    string OutputSchemaVersion,
    string OutputSchemaHash,
    string Model,
    WeeklyReviewAiOutputLanguage OutputLanguage,
    int ApproximateUtf8Bytes);

public sealed record QueueIctMarketAiAnalysisCommand(DateTimeOffset AsOfUtc,
    WeeklyReviewAiOutputLanguage OutputLanguage, bool ForceNewAnalysis);
public sealed record QueueIctMarketAiAnalysisResult(IctMarketAiAnalysisSummaryModel Analysis,
    bool CreatedNewRun, bool IsCompletedEquivalent);

public sealed record IctMarketAiAnalysisSummaryModel(
    Guid Id, Guid AgentRunId, DateTimeOffset AsOfUtc, IctMarketAiAnalysisStatus Status,
    string Model, string PromptVersion, string OutputSchemaVersion,
    WeeklyReviewAiOutputLanguage OutputLanguage, int Generation, bool IsCurrent, bool IsStale,
    DateTimeOffset? StaleSince, string? StaleReason, string? NqDecision, string? EsDecision,
    string? YmDecision, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt, int AttemptCount, decimal? EstimatedCost, string CostCurrency,
    string AiInputHash, string? ErrorCode, string? SafeFailureReason);

public sealed record IctMarketAiAnalysisDetailsModel(
    IctMarketAiAnalysisSummaryModel Summary,
    IctMarketAiOutput? Output,
    IReadOnlyList<IctMarketAiSourcePreview> Sources,
    string IctConfigurationVersion,
    string MarketDataInputHash,
    string IctAnalysisInputHash,
    string PromptHash,
    string OutputSchemaHash,
    int? InputTokens,
    int? OutputTokens,
    int? CachedInputTokens,
    int? ReasoningTokens,
    bool WasSemanticRepairUsed,
    string? ProviderResponseId,
    string? ProviderRequestId,
    string? ClientRequestId,
    string? ValidationSummaryJson);

public sealed record IctMarketAiStatusModel(Guid AnalysisId, IctMarketAiAnalysisStatus Status,
    int AttemptCount, int MaxAttempts, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt,
    DateTimeOffset? NextAttemptAt, string SafeProgressMessage, string? ErrorCode,
    string? SafeFailureReason, bool CanRetry, bool CanCancel, bool IsStale);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiOutput
{
    public string SchemaVersion { get; init; } = string.Empty;
    public DateTimeOffset AsOfUtc { get; init; }
    public string MarketCondition { get; init; } = string.Empty;
    public string CrossMarketSummary { get; init; } = string.Empty;
    public IctMarketAiCrossMarketOutput CrossMarket { get; init; } = new();
    public IReadOnlyList<IctMarketAiInstrumentOutput> Instruments { get; init; } = [];
    public IReadOnlyList<string> GlobalWarnings { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiCrossMarketOutput
{
    public string OverallAlignment { get; init; } = string.Empty;
    public bool SmtPresent { get; init; }
    public string? SmtDirection { get; init; }
    public string? LeaderInstrument { get; init; }
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<Guid> SupportingFeatureIds { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiInstrumentOutput
{
    public string Symbol { get; init; } = string.Empty;
    public string Bias { get; init; } = string.Empty;
    public string Decision { get; init; } = string.Empty;
    public string MarketSummary { get; init; } = string.Empty;
    public IctMarketAiLiquidityOutput? DrawOnLiquidity { get; init; }
    public IctMarketAiScenarioOutput? PrimaryScenario { get; init; }
    public IctMarketAiScenarioOutput? AlternativeScenario { get; init; }
    public IReadOnlyList<Guid> SupportingFeatureIds { get; init; } = [];
    public IReadOnlyList<Guid> OpposingFeatureIds { get; init; } = [];
    public IReadOnlyList<string> MissingConfirmations { get; init; } = [];
    public IReadOnlyList<string> NoTradeConditions { get; init; } = [];
    public IReadOnlyList<string> RiskWarnings { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiLiquidityOutput
{
    public Guid FeatureId { get; init; }
    public string Type { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public string Reason { get; init; } = string.Empty;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiScenarioOutput
{
    public Guid ScenarioId { get; init; }
    public string ModelCode { get; init; } = string.Empty;
    public string Direction { get; init; } = string.Empty;
    public string ScenarioState { get; init; } = string.Empty;
    public int ConfluenceScore { get; init; }
    public string Thesis { get; init; } = string.Empty;
    public decimal? EntryZoneLow { get; init; }
    public decimal? EntryZoneHigh { get; init; }
    public decimal? InvalidationPrice { get; init; }
    public IReadOnlyList<IctMarketAiObjectiveOutput> Objectives { get; init; } = [];
    public IReadOnlyList<string> RequiredConditionsAlreadySatisfied { get; init; } = [];
    public IReadOnlyList<string> RequiredConditionsStillMissing { get; init; } = [];
    public IReadOnlyList<Guid> SupportingFeatureIds { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IctMarketAiObjectiveOutput
{
    public decimal Price { get; init; }
    public Guid FeatureId { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed record IctMarketAiValidationContext(string ExpectedSchemaVersion,
    DateTimeOffset AsOfUtc, IctDailyMarketAnalysisInput Input);
public sealed record IctMarketAiValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static IctMarketAiValidationResult Success { get; } = new(true, []);
}

public sealed record IctMarketAnalysisAiProviderRequest(
    string SystemPrompt, string Instructions, string StructuredInputJson, string OutputSchemaJson,
    string PromptVersion, string OutputSchemaVersion, string Model, string ReasoningEffort,
    int MaximumOutputTokens, string ClientRequestId, bool IsSemanticRepair,
    IReadOnlyList<string> SemanticValidationErrors);

public sealed record IctMarketAnalysisAiProviderResult(string Provider, string? ProviderResponseId,
    string? ProviderRequestId, string Model, string CompletionStatus, string StructuredOutputJson,
    AiUsage Usage, IReadOnlyDictionary<string, string> ProcessingMetadata);

public sealed record IctMarketAiEvidenceModel(IReadOnlyList<IctAiFeatureEvidence> Features,
    IReadOnlyList<IctAiScenarioEvidence> Scenarios);
