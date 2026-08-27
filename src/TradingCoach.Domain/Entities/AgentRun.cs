using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class AgentRun
{
    private AgentRun()
    {
    }

    public AgentRun(
        string provider,
        string model,
        string promptVersion,
        string outputSchemaVersion,
        string inputHash,
        string analysisKey,
        int maxAttempts,
        DateTimeOffset createdAt)
        : this(AgentType.WeeklyTradingReview, provider, model, promptVersion,
            outputSchemaVersion, inputHash, analysisKey, maxAttempts, createdAt)
    {
    }

    public AgentRun(
        AgentType agentType,
        string provider,
        string model,
        string promptVersion,
        string outputSchemaVersion,
        string inputHash,
        string analysisKey,
        int maxAttempts,
        DateTimeOffset createdAt)
    {
        if (maxAttempts is < 1 or > 20)
        {
            throw new DomainValidationException("MaxAttempts must be between 1 and 20.");
        }

        Id = Guid.NewGuid();
        AgentType = Guard.Defined(agentType, nameof(agentType));
        Status = AgentRunStatus.Pending;
        Provider = Guard.Required(provider, nameof(provider));
        Model = Guard.Required(model, nameof(model));
        PromptVersion = Guard.Required(promptVersion, nameof(promptVersion));
        OutputSchemaVersion = Guard.Required(outputSchemaVersion, nameof(outputSchemaVersion));
        InputHash = Guard.Required(inputHash, nameof(inputHash));
        AnalysisKey = Guard.Required(analysisKey, nameof(analysisKey));
        MaxAttempts = maxAttempts;
        CostCurrency = "USD";
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public AgentType AgentType { get; private set; }
    public AgentRunStatus Status { get; private set; }
    public Guid? RelatedEntityId { get; private set; }
    public Guid? WeeklyReviewAiAnalysisId { get; private set; }
    public WeeklyReviewAiAnalysis? WeeklyReviewAiAnalysis { get; private set; }
    public Guid? IctMarketAiAnalysisId { get; private set; }
    public IctMarketAiAnalysis? IctMarketAiAnalysis { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string? Model { get; private set; }
    public string? PromptVersion { get; private set; }
    public string? OutputSchemaVersion { get; private set; }
    public string? InputHash { get; private set; }
    public string AnalysisKey { get; private set; } = string.Empty;
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public string? LeaseOwner { get; private set; }
    public DateTimeOffset? LeaseAcquiredAt { get; private set; }
    public DateTimeOffset? LeaseExpiresAt { get; private set; }
    public string? ProviderResponseId { get; private set; }
    public string? ProviderRequestId { get; private set; }
    public string? ClientRequestId { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorCategory { get; private set; }
    public bool IsTransientFailure { get; private set; }
    public int? InputTokens { get; private set; }
    public int? OutputTokens { get; private set; }
    public int? CachedInputTokens { get; private set; }
    public int? ReasoningTokens { get; private set; }
    public decimal? EstimatedCost { get; private set; }
    public string CostCurrency { get; private set; } = "USD";
    public string? PricingVersion { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void AttachAnalysis(Guid weeklyReviewAiAnalysisId)
    {
        if (WeeklyReviewAiAnalysisId is not null)
            throw new DomainValidationException("AgentRun is already attached to an AI analysis.");
        WeeklyReviewAiAnalysisId = Guard.NotEmpty(weeklyReviewAiAnalysisId, nameof(weeklyReviewAiAnalysisId));
        RelatedEntityId = weeklyReviewAiAnalysisId;
    }

    public void AttachIctMarketAnalysis(Guid analysisId)
    {
        if (IctMarketAiAnalysisId is not null || WeeklyReviewAiAnalysisId is not null)
            throw new DomainValidationException("AgentRun is already attached to an AI analysis.");
        if (AgentType != AgentType.DailyMarketAnalysis)
            throw new DomainValidationException("AgentRun has the wrong agent type for ICT market analysis.");
        IctMarketAiAnalysisId = Guard.NotEmpty(analysisId, nameof(analysisId));
        RelatedEntityId = analysisId;
    }

    public bool TryClaim(string leaseOwner, DateTimeOffset now, TimeSpan leaseDuration)
    {
        var utcNow = Guard.Utc(now);
        var eligible = Status == AgentRunStatus.Pending && (NextAttemptAt is null || NextAttemptAt <= utcNow)
            || Status == AgentRunStatus.Running && LeaseExpiresAt <= utcNow;
        if (!eligible || AttemptCount >= MaxAttempts || leaseDuration <= TimeSpan.Zero)
        {
            return false;
        }

        Status = AgentRunStatus.Running;
        AttemptCount++;
        LeaseOwner = Guard.Required(leaseOwner, nameof(leaseOwner));
        LeaseAcquiredAt = utcNow;
        LeaseExpiresAt = utcNow.Add(leaseDuration);
        StartedAt ??= utcNow;
        NextAttemptAt = null;
        ClientRequestId = $"{Id:D}-{AttemptCount}";
        ErrorCode = null;
        ErrorCategory = null;
        ErrorMessage = null;
        IsTransientFailure = false;
        UpdatedAt = utcNow;
        return true;
    }

    public bool IsLeasedBy(string owner, DateTimeOffset now) =>
        Status == AgentRunStatus.Running
        && string.Equals(LeaseOwner, owner, StringComparison.Ordinal)
        && LeaseExpiresAt > Guard.Utc(now);

    public void Complete(
        string actualModel,
        string? providerResponseId,
        string? providerRequestId,
        int inputTokens,
        int outputTokens,
        int cachedInputTokens,
        int reasoningTokens,
        decimal? estimatedCost,
        string? pricingVersion,
        DateTimeOffset completedAt)
    {
        RequireRunning();
        Status = AgentRunStatus.Completed;
        Model = Guard.Required(actualModel, nameof(actualModel));
        ProviderResponseId = Guard.Optional(providerResponseId);
        ProviderRequestId = Guard.Optional(providerRequestId);
        InputTokens = Guard.NonNegative(inputTokens, nameof(inputTokens));
        OutputTokens = Guard.NonNegative(outputTokens, nameof(outputTokens));
        CachedInputTokens = Guard.NonNegative(cachedInputTokens, nameof(cachedInputTokens));
        ReasoningTokens = Guard.NonNegative(reasoningTokens, nameof(reasoningTokens));
        EstimatedCost = estimatedCost is null ? null : Guard.NonNegative(estimatedCost.Value, nameof(estimatedCost));
        PricingVersion = Guard.Optional(pricingVersion);
        CompletedAt = Guard.Utc(completedAt);
        UpdatedAt = CompletedAt.Value;
        ReleaseLease();
    }

    public void ScheduleRetry(
        AiProviderFailureCategory category,
        string errorCode,
        string safeReason,
        DateTimeOffset nextAttemptAt,
        string? providerRequestId,
        DateTimeOffset failedAt)
    {
        RequireRunning();
        if (AttemptCount >= MaxAttempts)
        {
            Fail(category, errorCode, safeReason, false, providerRequestId, failedAt);
            return;
        }

        Status = AgentRunStatus.Pending;
        ErrorCategory = category.ToString();
        ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        ErrorMessage = Guard.Required(safeReason, nameof(safeReason));
        IsTransientFailure = true;
        ProviderRequestId = Guard.Optional(providerRequestId);
        NextAttemptAt = Guard.Utc(nextAttemptAt);
        UpdatedAt = Guard.Utc(failedAt);
        ReleaseLease();
    }

    public void Fail(
        AiProviderFailureCategory category,
        string errorCode,
        string safeReason,
        bool transient,
        string? providerRequestId,
        DateTimeOffset failedAt)
    {
        if (Status is not (AgentRunStatus.Running or AgentRunStatus.Pending))
        {
            throw new DomainValidationException("Only pending or running AgentRun records may fail.");
        }

        Status = AgentRunStatus.Failed;
        ErrorCategory = category.ToString();
        ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        ErrorMessage = Guard.Required(safeReason, nameof(safeReason));
        IsTransientFailure = transient;
        ProviderRequestId = Guard.Optional(providerRequestId);
        UpdatedAt = Guard.Utc(failedAt);
        ReleaseLease();
    }

    public void CancelPending(DateTimeOffset cancelledAt)
    {
        if (Status != AgentRunStatus.Pending)
        {
            throw new DomainValidationException("Only a pending AgentRun may be cancelled.");
        }

        Status = AgentRunStatus.Cancelled;
        UpdatedAt = Guard.Utc(cancelledAt);
        ReleaseLease();
    }

    public void ResetForExplicitRetry(DateTimeOffset retriedAt)
    {
        if (Status != AgentRunStatus.Failed)
        {
            throw new DomainValidationException("Only a failed AgentRun may be retried.");
        }

        Status = AgentRunStatus.Pending;
        AttemptCount = 0;
        NextAttemptAt = null;
        ErrorCode = null;
        ErrorCategory = null;
        ErrorMessage = null;
        IsTransientFailure = false;
        CompletedAt = null;
        UpdatedAt = Guard.Utc(retriedAt);
        ReleaseLease();
    }

    private void RequireRunning()
    {
        if (Status != AgentRunStatus.Running)
        {
            throw new DomainValidationException("AgentRun must be running.");
        }
    }

    private void ReleaseLease()
    {
        LeaseOwner = null;
        LeaseAcquiredAt = null;
        LeaseExpiresAt = null;
    }
}
