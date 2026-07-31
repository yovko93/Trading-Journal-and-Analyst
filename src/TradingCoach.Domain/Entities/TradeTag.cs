using TradingCoach.Domain.Common;

namespace TradingCoach.Domain.Entities;

public sealed class TradeTag
{
    private TradeTag()
    {
    }

    public TradeTag(Guid tradeId, Guid tagId, DateTimeOffset createdAt)
    {
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        TagId = Guard.NotEmpty(tagId, nameof(tagId));
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid TradeId { get; private set; }

    public Trade? Trade { get; private set; }

    public Guid TagId { get; private set; }

    public Tag? Tag { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
