using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class IctMarketAiAnalysis
{
    private IctMarketAiAnalysis() { }

    public IctMarketAiAnalysis(Guid userId, Guid agentRunId, DateTimeOffset asOfUtc,
        string ictConfigurationVersion, string marketDataInputHash, string ictAnalysisInputHash,
        string aiInputHash, string analysisKey, int generation, string provider, string model,
        string promptVersion, string promptHash, string outputSchemaVersion, string outputSchemaHash,
        WeeklyReviewAiOutputLanguage outputLanguage, string inputJson, DateTimeOffset createdAt)
    {
        if (generation < 1) throw new DomainValidationException("Generation must be positive.");
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        AgentRunId = Guard.NotEmpty(agentRunId, nameof(agentRunId));
        AsOfUtc = Guard.Utc(asOfUtc);
        IctConfigurationVersion = Guard.Required(ictConfigurationVersion, nameof(ictConfigurationVersion));
        MarketDataInputHash = RequireHash(marketDataInputHash, nameof(marketDataInputHash));
        IctAnalysisInputHash = RequireHash(ictAnalysisInputHash, nameof(ictAnalysisInputHash));
        AiInputHash = RequireHash(aiInputHash, nameof(aiInputHash));
        AnalysisKey = RequireHash(analysisKey, nameof(analysisKey));
        Generation = generation;
        Provider = Guard.Required(provider, nameof(provider));
        Model = Guard.Required(model, nameof(model));
        PromptVersion = Guard.Required(promptVersion, nameof(promptVersion));
        PromptHash = RequireHash(promptHash, nameof(promptHash));
        OutputSchemaVersion = Guard.Required(outputSchemaVersion, nameof(outputSchemaVersion));
        OutputSchemaHash = RequireHash(outputSchemaHash, nameof(outputSchemaHash));
        OutputLanguage = Guard.Defined(outputLanguage, nameof(outputLanguage));
        InputJson = Guard.Required(inputJson, nameof(inputJson));
        Status = IctMarketAiAnalysisStatus.Pending;
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid AgentRunId { get; private set; }
    public AgentRun? AgentRun { get; private set; }
    public DateTimeOffset AsOfUtc { get; private set; }
    public string IctConfigurationVersion { get; private set; } = string.Empty;
    public string MarketDataInputHash { get; private set; } = string.Empty;
    public string IctAnalysisInputHash { get; private set; } = string.Empty;
    public string AiInputHash { get; private set; } = string.Empty;
    public string AnalysisKey { get; private set; } = string.Empty;
    public int Generation { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string PromptHash { get; private set; } = string.Empty;
    public string OutputSchemaVersion { get; private set; } = string.Empty;
    public string OutputSchemaHash { get; private set; } = string.Empty;
    public IctMarketAiAnalysisStatus Status { get; private set; }
    public WeeklyReviewAiOutputLanguage OutputLanguage { get; private set; }
    public string InputJson { get; private set; } = string.Empty;
    public string? ProviderResponseId { get; private set; }
    public string? ProviderRequestId { get; private set; }
    public string? ClientRequestId { get; private set; }
    public string? StructuredOutputJson { get; private set; }
    public string? ValidationSummaryJson { get; private set; }
    public string? NqDecision { get; private set; }
    public string? EsDecision { get; private set; }
    public string? YmDecision { get; private set; }
    public bool WasSemanticRepairUsed { get; private set; }
    public bool IsCurrent { get; private set; }
    public bool IsStale { get; private set; }
    public DateTimeOffset? StaleSince { get; private set; }
    public string? StaleReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public DateTimeOffset? SupersededAt { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorCategory { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public ICollection<IctMarketAiAnalysisIctRun> Sources { get; private set; } = [];

    public void Start(string clientRequestId, DateTimeOffset startedAt)
    {
        if (Status is not (IctMarketAiAnalysisStatus.Pending or IctMarketAiAnalysisStatus.Running))
            throw new DomainValidationException("Only pending market analyses may start.");
        Status = IctMarketAiAnalysisStatus.Running;
        ClientRequestId = Guard.Required(clientRequestId, nameof(clientRequestId));
        StartedAt ??= Guard.Utc(startedAt);
        ErrorCode = ErrorCategory = SafeFailureReason = null;
    }

    public void Complete(string actualModel, string structuredOutputJson, string? validationSummaryJson,
        string? providerResponseId, string? providerRequestId, bool repairUsed,
        string nqDecision, string esDecision, string ymDecision, DateTimeOffset completedAt)
    {
        if (Status != IctMarketAiAnalysisStatus.Running)
            throw new DomainValidationException("Only a running market analysis may complete.");
        Status = IctMarketAiAnalysisStatus.Completed;
        Model = Guard.Required(actualModel, nameof(actualModel));
        StructuredOutputJson = Guard.Required(structuredOutputJson, nameof(structuredOutputJson));
        ValidationSummaryJson = Guard.Optional(validationSummaryJson);
        ProviderResponseId = Guard.Optional(providerResponseId);
        ProviderRequestId = Guard.Optional(providerRequestId);
        WasSemanticRepairUsed = repairUsed;
        NqDecision = Guard.Required(nqDecision, nameof(nqDecision));
        EsDecision = Guard.Required(esDecision, nameof(esDecision));
        YmDecision = Guard.Required(ymDecision, nameof(ymDecision));
        IsCurrent = true;
        CompletedAt = Guard.Utc(completedAt);
        FailedAt = null;
    }

    public void Fail(AiProviderFailureCategory category, string code, string reason,
        string? validationSummaryJson, DateTimeOffset failedAt)
    {
        if (Status is not (IctMarketAiAnalysisStatus.Pending or IctMarketAiAnalysisStatus.Running))
            throw new DomainValidationException("Only pending or running market analyses may fail.");
        Status = IctMarketAiAnalysisStatus.Failed;
        ErrorCategory = category.ToString();
        ErrorCode = Guard.Required(code, nameof(code));
        SafeFailureReason = Guard.Required(reason, nameof(reason));
        ValidationSummaryJson = Guard.Optional(validationSummaryJson);
        FailedAt = Guard.Utc(failedAt);
        IsCurrent = false;
    }

    public void ReturnToPendingForAutomaticRetry(DateTimeOffset updatedAt)
    {
        if (Status != IctMarketAiAnalysisStatus.Running)
            throw new DomainValidationException("Only a running market analysis may return to pending.");
        Status = IctMarketAiAnalysisStatus.Pending;
        SafeFailureReason = "The provider request will be retried after a temporary failure.";
        _ = Guard.Utc(updatedAt);
    }

    public void ResetForRetry(DateTimeOffset retriedAt)
    {
        if (Status != IctMarketAiAnalysisStatus.Failed)
            throw new DomainValidationException("Only a failed market analysis may be retried.");
        Status = IctMarketAiAnalysisStatus.Pending;
        StartedAt = FailedAt = null;
        ErrorCode = ErrorCategory = SafeFailureReason = ValidationSummaryJson = ClientRequestId = null;
        _ = Guard.Utc(retriedAt);
    }

    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (Status != IctMarketAiAnalysisStatus.Pending)
            throw new DomainValidationException("Only a pending market analysis may be cancelled.");
        Status = IctMarketAiAnalysisStatus.Cancelled;
        FailedAt = Guard.Utc(cancelledAt);
        SafeFailureReason = "The queued AI market analysis was cancelled by the user.";
        IsCurrent = false;
    }

    public void Supersede(DateTimeOffset at)
    {
        if (Status == IctMarketAiAnalysisStatus.Completed) Status = IctMarketAiAnalysisStatus.Superseded;
        IsCurrent = false;
        SupersededAt ??= Guard.Utc(at);
    }

    public void MarkStale(DateTimeOffset at, string reason)
    {
        if (IsStale) return;
        IsStale = true;
        IsCurrent = false;
        StaleSince = Guard.Utc(at);
        StaleReason = Guard.Required(reason, nameof(reason));
    }

    private static string RequireHash(string value, string name)
    {
        var hash = Guard.Required(value, name).ToUpperInvariant();
        if (hash.Length != 64 || hash.Any(character => !Uri.IsHexDigit(character)))
            throw new DomainValidationException($"{name} must be a SHA-256 hash.");
        return hash;
    }
}

public sealed class IctMarketAiAnalysisIctRun
{
    private IctMarketAiAnalysisIctRun() { }

    public IctMarketAiAnalysisIctRun(Guid analysisId, Guid ictAnalysisRunId, string rootSymbol,
        string marketDataInputHash, string ictAnalysisInputHash)
    {
        IctMarketAiAnalysisId = Guard.NotEmpty(analysisId, nameof(analysisId));
        IctAnalysisRunId = Guard.NotEmpty(ictAnalysisRunId, nameof(ictAnalysisRunId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        MarketDataInputHash = RequireHash(marketDataInputHash, nameof(marketDataInputHash));
        IctAnalysisInputHash = RequireHash(ictAnalysisInputHash, nameof(ictAnalysisInputHash));
    }

    public Guid IctMarketAiAnalysisId { get; private set; }
    public IctMarketAiAnalysis? IctMarketAiAnalysis { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public string MarketDataInputHash { get; private set; } = string.Empty;
    public string IctAnalysisInputHash { get; private set; } = string.Empty;

    private static string RequireHash(string value, string name)
    {
        var hash = Guard.Required(value, name).ToUpperInvariant();
        if (hash.Length != 64 || hash.Any(character => !Uri.IsHexDigit(character)))
            throw new DomainValidationException($"{name} must be a SHA-256 hash.");
        return hash;
    }
}
