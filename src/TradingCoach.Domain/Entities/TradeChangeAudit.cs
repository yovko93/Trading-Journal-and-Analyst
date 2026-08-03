using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class TradeChangeAudit
{
    private TradeChangeAudit() { }

    public TradeChangeAudit(Guid tradeId, Guid tradingAccountId, Guid userId, TradeChangeType changeType,
        string changedFieldsJson, string? previousValuesJson, string? newValuesJson, string? reason,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        UserId = Guard.NotEmpty(userId, nameof(userId));
        ChangeType = Guard.Defined(changeType, nameof(changeType));
        ChangedFieldsJson = Guard.Required(changedFieldsJson, nameof(changedFieldsJson));
        PreviousValuesJson = Guard.Optional(previousValuesJson);
        NewValuesJson = Guard.Optional(newValuesJson);
        Reason = Guard.Optional(reason);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid TradeId { get; private set; }
    public Trade? Trade { get; private set; }
    public Guid TradingAccountId { get; private set; }
    public Guid UserId { get; private set; }
    public TradeChangeType ChangeType { get; private set; }
    public string ChangedFieldsJson { get; private set; } = "[]";
    public string? PreviousValuesJson { get; private set; }
    public string? NewValuesJson { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
