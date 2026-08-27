using System.Text.Json.Serialization;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record WeeklyReviewAiPrivacyOptions(
    bool IncludeTradeNotes = true,
    bool IncludeJournalExcerpts = true,
    bool IncludeSetupDescriptions = false,
    bool IncludeMistakeNotes = true,
    WeeklyReviewAiOutputLanguage OutputLanguage = WeeklyReviewAiOutputLanguage.English);

public sealed record WeeklyReviewAiRuntimeSettings(
    bool Enabled,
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
    int TradeNotesMaximumCharacters,
    int JournalExcerptMaximumCharacters,
    int ClassificationNotesMaximumCharacters,
    int SetupDescriptionMaximumCharacters,
    int MistakeNotesMaximumCharacters,
    int TotalUserTextMaximumCharacters,
    string PricingVersion,
    IReadOnlyDictionary<string, AiModelPricing> Pricing);

public sealed record AiModelPricing(
    decimal? InputPerMillionUsd,
    decimal? CachedInputPerMillionUsd,
    decimal? OutputPerMillionUsd,
    DateOnly? EffectiveFrom = null);

public sealed record WeeklyReviewAiPromptAsset(
    string PromptVersion,
    string SystemPrompt,
    string Instructions,
    string PromptHash,
    string OutputSchemaVersion,
    string OutputSchemaJson,
    string OutputSchemaHash);

public sealed record WeeklyReviewAiInputPreview(
    string StructuredInputJson,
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
    string AnalysisKey,
    WeeklyReviewAiPrivacyOptions PrivacyOptions);

public sealed record QueueWeeklyReviewAiAnalysisCommand(
    Guid TradingAccountId,
    Guid WeeklyReviewId,
    WeeklyReviewAiPrivacyOptions PrivacyOptions,
    bool ForceNewAnalysis);

public sealed record QueueWeeklyReviewAiAnalysisResult(
    WeeklyReviewAiAnalysisSummaryModel Analysis,
    bool CreatedNewRun,
    bool IsCompletedEquivalent);

public sealed record WeeklyReviewAiAnalysisSummaryModel(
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

public sealed record WeeklyReviewAiAnalysisDetailsModel(
    WeeklyReviewAiAnalysisSummaryModel Summary,
    string? MainTheme,
    IReadOnlyList<WeeklyReviewAiInsight> Strengths,
    IReadOnlyList<WeeklyReviewAiInsight> Weaknesses,
    IReadOnlyList<WeeklyReviewAiInsight> BehavioralPatterns,
    IReadOnlyList<WeeklyReviewAiInsight> RuleViolations,
    IReadOnlyList<WeeklyReviewAiInsight> RiskObservations,
    IReadOnlyList<WeeklyReviewAiPriority> NextWeekPriorities,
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

public sealed record WeeklyReviewAiStatusModel(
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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class WeeklyReviewAiOutput
{
    public string SchemaVersion { get; init; } = string.Empty;
    public string AnalysisStatus { get; init; } = string.Empty;
    public string OverallAssessment { get; init; } = string.Empty;
    public string ExecutiveSummary { get; init; } = string.Empty;
    public string MainTheme { get; init; } = string.Empty;
    public IReadOnlyList<WeeklyReviewAiInsight> Strengths { get; init; } = [];
    public IReadOnlyList<WeeklyReviewAiInsight> Weaknesses { get; init; } = [];
    public IReadOnlyList<WeeklyReviewAiInsight> BehavioralPatterns { get; init; } = [];
    public IReadOnlyList<WeeklyReviewAiInsight> RuleViolations { get; init; } = [];
    public IReadOnlyList<WeeklyReviewAiInsight> RiskObservations { get; init; } = [];
    public IReadOnlyList<WeeklyReviewAiPriority> NextWeekPriorities { get; init; } = [];
    public IReadOnlyList<string> DataLimitations { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WeeklyReviewAiInsight
{
    public string Title { get; init; } = string.Empty;
    public string Observation { get; init; } = string.Empty;
    public string EvidenceSummary { get; init; } = string.Empty;
    public string Recommendation { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public string Confidence { get; init; } = string.Empty;
    public IReadOnlyList<Guid> SupportingTradeIds { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WeeklyReviewAiPriority
{
    public int Priority { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Rationale { get; init; } = string.Empty;
    public string SuccessMeasure { get; init; } = string.Empty;
    public IReadOnlyList<Guid> SupportingTradeIds { get; init; } = [];
}

public sealed record WeeklyReviewAiValidationContext(
    string ExpectedSchemaVersion,
    IReadOnlySet<Guid> AllowedTradeIds,
    int TradeCount,
    IReadOnlySet<decimal> AuthoritativeMoneyValues);

public sealed record WeeklyReviewAiValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors)
{
    public static WeeklyReviewAiValidationResult Success { get; } = new(true, []);
}

public sealed record AiUsage(
    int InputTokens,
    int OutputTokens,
    int CachedInputTokens,
    int ReasoningTokens);

public sealed record AiCostEstimate(decimal Amount, string Currency, string PricingVersion);

public sealed record WeeklyReviewAiProviderRequest(
    string SystemPrompt,
    string Instructions,
    string StructuredInputJson,
    string OutputSchemaJson,
    string PromptVersion,
    string OutputSchemaVersion,
    string Model,
    string ReasoningEffort,
    int MaximumOutputTokens,
    string ClientRequestId,
    bool IsSemanticRepair,
    IReadOnlyList<string> SemanticValidationErrors)
{
    public string InputEnvelopeName { get; init; } = "WEEKLY_REVIEW";
    public string OutputFormatName { get; init; } = "weekly_review_output";
    public string OutputDescription { get; init; } = "Evidence-linked weekly trading review interpretation";
}

public sealed record WeeklyReviewAiProviderResult(
    string Provider,
    string? ProviderResponseId,
    string? ProviderRequestId,
    string Model,
    string CompletionStatus,
    string StructuredOutputJson,
    AiUsage Usage,
    IReadOnlyDictionary<string, string> ProcessingMetadata);
