namespace TradingCoach.Application.Exceptions;

public sealed class TradeConcurrencyException(Guid tradeId)
    : Exception($"Trade '{tradeId}' was changed after it was loaded. Reload it and retry.")
{
    public Guid TradeId { get; } = tradeId;
}
