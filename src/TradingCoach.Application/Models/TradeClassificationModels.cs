using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record TradeMistakeAssignmentCommand(Guid TradingMistakeId, MistakeSeverity Severity, string? Notes);

public sealed record UpdateTradeClassificationCommand(
    Guid TradeId,
    Guid? TradingSetupId,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan,
    decimal? PlannedRiskAmount,
    decimal? InitialStopPrice,
    decimal? PlannedTargetPrice,
    string? Notes,
    string? ClassificationNotes,
    TradeReviewStatus ReviewStatus,
    IReadOnlyCollection<Guid> TagIds,
    IReadOnlyCollection<TradeMistakeAssignmentCommand> Mistakes,
    string ExpectedConcurrencyToken);

public sealed record FreezeTradeCommand(Guid TradeId, string ExpectedConcurrencyToken);
public sealed record UnfreezeTradeCommand(Guid TradeId, string Reason, string ExpectedConcurrencyToken);
public sealed record CorrectTradeMetadataCommand(Guid TradeId, string Instrument, string? ContractSymbol,
    string Reason, string ExpectedConcurrencyToken);

public sealed record TradeTagModel(Guid Id, string Name, string? Description, bool IsActive, bool IsArchived, int UsageCount);
public sealed record TradeSetupModel(Guid Id, string Name, string? Description, string? EntryModel,
    string? ConfirmationRules, string? InvalidationRules, string? TargetingRules,
    bool IsActive, bool IsArchived, int UsageCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record TradeMistakeDefinitionModel(Guid Id, string Name, string? Description, MistakeCategory Category,
    MistakeSeverity DefaultSeverity, bool IsActive, bool IsArchived, int UsageCount,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AssignedTradeMistakeModel(Guid Id, string Name, MistakeCategory Category,
    MistakeSeverity Severity, string? Notes);

public sealed record TradeClassificationModel(
    Guid TradeId,
    Guid TradingAccountId,
    TradeReviewStatus ReviewStatus,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset? FrozenAt,
    DateTimeOffset? ClassificationUpdatedAt,
    string ConcurrencyToken,
    Guid? TradingSetupId,
    string? SetupName,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan,
    decimal? PlannedRiskAmount,
    decimal? InitialStopPrice,
    decimal? PlannedTargetPrice,
    string? Notes,
    string? ClassificationNotes,
    IReadOnlyList<TradeTagModel> Tags,
    IReadOnlyList<AssignedTradeMistakeModel> Mistakes,
    int AffectedReviewCount,
    int StaleReviewCount);

public sealed record TradeAuditEntryModel(Guid Id, TradeChangeType ChangeType, string ChangedFieldsJson,
    string? PreviousValuesJson, string? NewValuesJson, string? Reason, DateTimeOffset CreatedAt);

public sealed record SaveTradingSetupCommand(Guid? Id, string Name, string? Description, string? EntryModel,
    string? ConfirmationRules, string? InvalidationRules, string? TargetingRules);
public sealed record SaveTradingMistakeCommand(Guid? Id, string Name, string? Description,
    MistakeCategory Category, MistakeSeverity DefaultSeverity);
public sealed record SaveTagCommand(Guid? Id, string Name, string? Description);

public sealed record UpdateJournalEntryCommand(JournalEntryType EntryType, TraderEmotion Emotion,
    int? ConfidenceScore, int? DisciplineScore, string Content, string ExpectedConcurrencyToken);

public enum BulkClassificationOperation { AssignSetup, AssignSession, AssignBias, AssignFollowedPlan, AttachTag, SetReviewStatus }
public sealed record BulkClassificationItem(Guid TradeId, string ExpectedConcurrencyToken);
public sealed record BulkClassificationCommand(BulkClassificationOperation Operation, string? Value,
    IReadOnlyCollection<BulkClassificationItem> Items);
public sealed record BulkClassificationItemResult(Guid TradeId, bool Succeeded, string? Code,
    string? Message, string? ConcurrencyToken);
public sealed record BulkClassificationResult(IReadOnlyList<BulkClassificationItemResult> Items);
