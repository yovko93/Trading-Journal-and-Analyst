using TradingCoach.Domain.Common;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewTradeReference
{
    private WeeklyReviewTradeReference()
    {
    }

    public WeeklyReviewTradeReference(Guid weeklyReviewFindingId, Guid tradeId)
    {
        WeeklyReviewFindingId = Guard.NotEmpty(weeklyReviewFindingId, nameof(weeklyReviewFindingId));
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
    }

    public Guid WeeklyReviewFindingId { get; private set; }

    public WeeklyReviewFinding? WeeklyReviewFinding { get; private set; }

    public Guid TradeId { get; private set; }

    public Trade? Trade { get; private set; }
}
