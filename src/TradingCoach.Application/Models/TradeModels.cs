using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record CreateTradeCommand(
    Guid TradingAccountId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    DateTimeOffset OpenedAt,
    decimal? InitialStopPrice,
    decimal? PlannedTargetPrice,
    decimal? PlannedRiskAmount,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan,
    string? SetupName,
    string? Notes);

public sealed record AddTradeExecutionCommand(
    string? ExternalExecutionId,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    ExecutionType ExecutionType);

public sealed record AddTradeJournalEntryCommand(
    JournalEntryType EntryType,
    TraderEmotion Emotion,
    int? ConfidenceScore,
    int? DisciplineScore,
    string Content);

public sealed record TradeQuery(
    Guid? TradingAccountId,
    string? Instrument,
    TradeStatus? Status,
    int Page,
    int PageSize,
    Guid? TradingSetupId = null,
    TradingSession? Session = null,
    TradeReviewStatus? ReviewStatus = null,
    bool? FollowedTradingPlan = null,
    Guid? TradingMistakeId = null,
    Guid? TagId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);

public sealed record TradeExecutionModel(
    Guid Id,
    string? ExternalExecutionId,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    ExecutionType ExecutionType,
    DateTimeOffset CreatedAt);

public sealed record TradeJournalEntryModel(
    Guid Id,
    JournalEntryType EntryType,
    TraderEmotion Emotion,
    int? ConfidenceScore,
    int? DisciplineScore,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsDeleted = false,
    DateTimeOffset? DeletedAt = null);

public sealed record TradeModel(
    Guid Id,
    Guid TradingAccountId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    TradeStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    decimal? InitialStopPrice,
    decimal? PlannedTargetPrice,
    decimal? PlannedRiskAmount,
    decimal? GrossProfitLoss,
    decimal? NetProfitLoss,
    decimal? Commission,
    decimal? Fees,
    decimal? AverageEntryPrice,
    decimal? AverageExitPrice,
    decimal EnteredQuantity,
    decimal ExitedQuantity,
    decimal OpenQuantity,
    int ExecutionCount,
    decimal? RMultiple,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan,
    string? SetupName,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<TradeExecutionModel> Executions,
    IReadOnlyList<TradeJournalEntryModel> JournalEntries,
    TradeReviewStatus ReviewStatus = TradeReviewStatus.Unreviewed,
    DateTimeOffset? ReviewedAt = null,
    DateTimeOffset? FrozenAt = null,
    DateTimeOffset? ClassificationUpdatedAt = null,
    string ConcurrencyToken = "",
    Guid? TradingSetupId = null,
    string? ClassificationNotes = null,
    IReadOnlyList<TradeTagModel>? Tags = null,
    IReadOnlyList<AssignedTradeMistakeModel>? Mistakes = null,
    int AffectedReviewCount = 0,
    int StaleReviewCount = 0);
