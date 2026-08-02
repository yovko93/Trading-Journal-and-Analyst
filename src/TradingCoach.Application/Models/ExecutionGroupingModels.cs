using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record GroupingExecutionInput(
    Guid ImportedExecutionId,
    int SourceRowNumber,
    string Instrument,
    string? ContractSymbol,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    string SourceExecutionKey)
{
    public string GroupingKey => ContractSymbol ?? Instrument;
}

public sealed record GroupingSeed(
    Guid TradeId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    decimal SignedPosition,
    DateTimeOffset OpenedAt,
    DateTimeOffset LatestExecutionAt)
{
    public string GroupingKey => ContractSymbol ?? Instrument;
}

public sealed record GroupedExecutionFragment(
    Guid ImportedExecutionId,
    int SourceRowNumber,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    ExecutionType ExecutionType,
    string SourceExecutionKey);

public sealed record LogicalTradeGroupingPlan(
    int Sequence,
    Guid? ExistingTradeId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<GroupedExecutionFragment> Fragments);

public sealed record SkippedGroupingExecution(
    Guid ImportedExecutionId,
    int SourceRowNumber,
    string ErrorCode,
    string ErrorMessage);

public sealed record DeterministicGroupingPlan(
    IReadOnlyList<LogicalTradeGroupingPlan> Trades,
    IReadOnlyList<SkippedGroupingExecution> SkippedExecutions);

public sealed record TradeCalculationExecution(
    ExecutionSide Side,
    ExecutionType ExecutionType,
    decimal Price,
    decimal Quantity,
    decimal Commission,
    decimal Fees,
    DateTimeOffset ExecutedAt);

public sealed record TradeStatistics(
    decimal? AverageEntryPrice,
    decimal? AverageExitPrice,
    decimal EnteredQuantity,
    decimal ExitedQuantity,
    decimal OpenQuantity,
    decimal TotalCommission,
    decimal TotalFees,
    decimal? GrossProfitLoss,
    decimal? NetProfitLoss,
    int ExecutionCount);
