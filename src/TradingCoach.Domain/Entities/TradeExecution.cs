using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class TradeExecution
{
    private TradeExecution()
    {
    }

    public TradeExecution(
        Guid tradeId,
        string? externalExecutionId,
        ExecutionSide side,
        decimal price,
        decimal quantity,
        DateTimeOffset executedAt,
        decimal commission,
        decimal fees,
        ExecutionType executionType,
        DateTimeOffset createdAt,
        Guid? importedExecutionId = null)
    {
        Id = Guid.NewGuid();
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        ExternalExecutionId = Guard.Optional(externalExecutionId);
        Side = Guard.Defined(side, nameof(side));
        Price = Guard.Positive(price, nameof(price));
        Quantity = Guard.Positive(quantity, nameof(quantity));
        ExecutedAt = Guard.Utc(executedAt);
        Commission = Guard.NonNegative(commission, nameof(commission));
        Fees = Guard.NonNegative(fees, nameof(fees));
        ExecutionType = Guard.Defined(executionType, nameof(executionType));
        CreatedAt = Guard.Utc(createdAt);
        ImportedExecutionId = importedExecutionId;
    }

    public Guid Id { get; private set; }

    public Guid TradeId { get; private set; }

    public Trade? Trade { get; private set; }

    public string? ExternalExecutionId { get; private set; }

    public ExecutionSide Side { get; private set; }

    public decimal Price { get; private set; }

    public decimal Quantity { get; private set; }

    public DateTimeOffset ExecutedAt { get; private set; }

    public decimal Commission { get; private set; }

    public decimal Fees { get; private set; }

    public ExecutionType ExecutionType { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? ImportedExecutionId { get; private set; }

    public ImportedExecution? ImportedExecution { get; private set; }
}
