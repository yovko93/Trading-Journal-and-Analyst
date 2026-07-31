using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class AgentRun
{
    private AgentRun()
    {
    }

    public AgentRun(
        AgentType agentType,
        AgentRunStatus status,
        Guid? relatedEntityId,
        string? model,
        string? promptVersion,
        string? inputHash,
        int? inputTokens,
        int? outputTokens,
        decimal? estimatedCost,
        string? errorMessage,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        AgentType = Guard.Defined(agentType, nameof(agentType));
        Status = Guard.Defined(status, nameof(status));
        RelatedEntityId = relatedEntityId;
        Model = Guard.Optional(model);
        PromptVersion = Guard.Optional(promptVersion);
        InputHash = Guard.Optional(inputHash);
        InputTokens = inputTokens is null ? null : Guard.NonNegative(inputTokens.Value, nameof(inputTokens));
        OutputTokens = outputTokens is null ? null : Guard.NonNegative(outputTokens.Value, nameof(outputTokens));
        EstimatedCost = estimatedCost is null ? null : Guard.NonNegative(estimatedCost.Value, nameof(estimatedCost));
        ErrorMessage = Guard.Optional(errorMessage);
        StartedAt = Guard.Utc(startedAt);
        CompletedAt = completedAt is null ? null : Guard.Utc(completedAt.Value);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public AgentType AgentType { get; private set; }

    public AgentRunStatus Status { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    public string? Model { get; private set; }

    public string? PromptVersion { get; private set; }

    public string? InputHash { get; private set; }

    public int? InputTokens { get; private set; }

    public int? OutputTokens { get; private set; }

    public decimal? EstimatedCost { get; private set; }

    public string? ErrorMessage { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
