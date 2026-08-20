using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewAiAnalysis
{
    private WeeklyReviewAiAnalysis()
    {
    }

    public WeeklyReviewAiAnalysis(
        Guid weeklyReviewId,
        Guid agentRunId,
        string provider,
        string model,
        string promptVersion,
        string promptHash,
        string outputSchemaVersion,
        string outputSchemaHash,
        string weeklyReviewInputHash,
        string aiInputHash,
        string analysisKey,
        int generation,
        string inputJson,
        WeeklyReviewAiOutputLanguage outputLanguage,
        bool includedTradeNotes,
        bool includedJournalExcerpts,
        bool includedSetupDescriptions,
        bool includedMistakeNotes,
        DateTimeOffset createdAt)
    {
        if (generation < 1) throw new DomainValidationException("Generation must be positive.");
        Id = Guid.NewGuid();
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        AgentRunId = Guard.NotEmpty(agentRunId, nameof(agentRunId));
        Provider = Guard.Required(provider, nameof(provider));
        Model = Guard.Required(model, nameof(model));
        PromptVersion = Guard.Required(promptVersion, nameof(promptVersion));
        PromptHash = Guard.Required(promptHash, nameof(promptHash));
        OutputSchemaVersion = Guard.Required(outputSchemaVersion, nameof(outputSchemaVersion));
        OutputSchemaHash = Guard.Required(outputSchemaHash, nameof(outputSchemaHash));
        WeeklyReviewInputHash = Guard.Required(weeklyReviewInputHash, nameof(weeklyReviewInputHash));
        AiInputHash = Guard.Required(aiInputHash, nameof(aiInputHash));
        AnalysisKey = Guard.Required(analysisKey, nameof(analysisKey));
        Generation = generation;
        InputJson = Guard.Required(inputJson, nameof(inputJson));
        OutputLanguage = Guard.Defined(outputLanguage, nameof(outputLanguage));
        IncludedTradeNotes = includedTradeNotes;
        IncludedJournalExcerpts = includedJournalExcerpts;
        IncludedSetupDescriptions = includedSetupDescriptions;
        IncludedMistakeNotes = includedMistakeNotes;
        Status = WeeklyReviewAiAnalysisStatus.Pending;
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid WeeklyReviewId { get; private set; }
    public WeeklyReview? WeeklyReview { get; private set; }
    public Guid AgentRunId { get; private set; }
    public AgentRun? AgentRun { get; private set; }
    public WeeklyReviewAiAnalysisStatus Status { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string PromptHash { get; private set; } = string.Empty;
    public string OutputSchemaVersion { get; private set; } = string.Empty;
    public string OutputSchemaHash { get; private set; } = string.Empty;
    public string WeeklyReviewInputHash { get; private set; } = string.Empty;
    public string AiInputHash { get; private set; } = string.Empty;
    public string AnalysisKey { get; private set; } = string.Empty;
    public int Generation { get; private set; }
    public string InputJson { get; private set; } = string.Empty;
    public WeeklyReviewAiOutputLanguage OutputLanguage { get; private set; }
    public string? ProviderResponseId { get; private set; }
    public string? ProviderRequestId { get; private set; }
    public string? ClientRequestId { get; private set; }
    public string? OverallAssessment { get; private set; }
    public string? ExecutiveSummary { get; private set; }
    public string? MainTheme { get; private set; }
    public string? StructuredOutputJson { get; private set; }
    public string? ValidationSummaryJson { get; private set; }
    public bool IncludedTradeNotes { get; private set; }
    public bool IncludedJournalExcerpts { get; private set; }
    public bool IncludedSetupDescriptions { get; private set; }
    public bool IncludedMistakeNotes { get; private set; }
    public bool WasSemanticRepairUsed { get; private set; }
    public bool IsCurrent { get; private set; }
    public DateTimeOffset? SupersededAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorCategory { get; private set; }

    public void Start(string clientRequestId, DateTimeOffset startedAt)
    {
        if (Status is not (WeeklyReviewAiAnalysisStatus.Pending or WeeklyReviewAiAnalysisStatus.Running))
            throw new DomainValidationException("Only pending AI analyses may start.");
        Status = WeeklyReviewAiAnalysisStatus.Running;
        ClientRequestId = Guard.Required(clientRequestId, nameof(clientRequestId));
        StartedAt ??= Guard.Utc(startedAt);
        SafeFailureReason = null;
        ErrorCode = null;
        ErrorCategory = null;
    }

    public void Complete(
        string actualModel,
        string overallAssessment,
        string executiveSummary,
        string mainTheme,
        string structuredOutputJson,
        string? validationSummaryJson,
        string? providerResponseId,
        string? providerRequestId,
        bool repairUsed,
        DateTimeOffset completedAt)
    {
        if (Status != WeeklyReviewAiAnalysisStatus.Running)
            throw new DomainValidationException("Only a running AI analysis may complete.");
        Status = WeeklyReviewAiAnalysisStatus.Completed;
        Model = Guard.Required(actualModel, nameof(actualModel));
        OverallAssessment = Guard.Required(overallAssessment, nameof(overallAssessment));
        ExecutiveSummary = Guard.Required(executiveSummary, nameof(executiveSummary));
        MainTheme = Guard.Required(mainTheme, nameof(mainTheme));
        StructuredOutputJson = Guard.Required(structuredOutputJson, nameof(structuredOutputJson));
        ValidationSummaryJson = Guard.Optional(validationSummaryJson);
        ProviderResponseId = Guard.Optional(providerResponseId);
        ProviderRequestId = Guard.Optional(providerRequestId);
        WasSemanticRepairUsed = repairUsed;
        IsCurrent = true;
        CompletedAt = Guard.Utc(completedAt);
        FailedAt = null;
        SafeFailureReason = null;
        ErrorCode = null;
        ErrorCategory = null;
    }

    public void Fail(AiProviderFailureCategory category, string errorCode, string safeReason, string? validationSummaryJson, DateTimeOffset failedAt)
    {
        if (Status is not (WeeklyReviewAiAnalysisStatus.Pending or WeeklyReviewAiAnalysisStatus.Running))
            throw new DomainValidationException("Only pending or running AI analyses may fail.");
        Status = WeeklyReviewAiAnalysisStatus.Failed;
        ErrorCategory = category.ToString();
        ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        SafeFailureReason = Guard.Required(safeReason, nameof(safeReason));
        ValidationSummaryJson = Guard.Optional(validationSummaryJson);
        FailedAt = Guard.Utc(failedAt);
        IsCurrent = false;
    }

    public void ResetForRetry(DateTimeOffset retriedAt)
    {
        if (Status != WeeklyReviewAiAnalysisStatus.Failed)
            throw new DomainValidationException("Only a failed AI analysis may be retried.");
        Status = WeeklyReviewAiAnalysisStatus.Pending;
        StartedAt = null;
        FailedAt = null;
        SafeFailureReason = null;
        ErrorCode = null;
        ErrorCategory = null;
        ValidationSummaryJson = null;
        ClientRequestId = null;
        _ = Guard.Utc(retriedAt);
    }

    public void ReturnToPendingForAutomaticRetry(DateTimeOffset updatedAt)
    {
        if (Status != WeeklyReviewAiAnalysisStatus.Running)
            throw new DomainValidationException("Only a running AI analysis may return to pending.");
        Status = WeeklyReviewAiAnalysisStatus.Pending;
        SafeFailureReason = "The provider request will be retried after a temporary failure.";
        _ = Guard.Utc(updatedAt);
    }

    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (Status != WeeklyReviewAiAnalysisStatus.Pending)
            throw new DomainValidationException("Only a pending AI analysis may be cancelled.");
        Status = WeeklyReviewAiAnalysisStatus.Cancelled;
        IsCurrent = false;
        FailedAt = Guard.Utc(cancelledAt);
        SafeFailureReason = "The queued AI analysis was cancelled by the user.";
    }

    public void Supersede(DateTimeOffset supersededAt)
    {
        if (!IsCurrent && Status == WeeklyReviewAiAnalysisStatus.Superseded) return;
        if (Status == WeeklyReviewAiAnalysisStatus.Completed)
            Status = WeeklyReviewAiAnalysisStatus.Superseded;
        IsCurrent = false;
        SupersededAt ??= Guard.Utc(supersededAt);
    }
}
