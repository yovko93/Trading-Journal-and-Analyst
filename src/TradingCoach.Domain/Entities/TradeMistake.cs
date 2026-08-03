using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class TradeMistake
{
    private TradeMistake() { }

    public TradeMistake(Guid tradeId, Guid tradingMistakeId, MistakeSeverity severity,
        string? notes, DateTimeOffset createdAt)
    {
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        TradingMistakeId = Guard.NotEmpty(tradingMistakeId, nameof(tradingMistakeId));
        Severity = Guard.Defined(severity, nameof(severity));
        Notes = Guard.Optional(notes);
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid TradeId { get; private set; }
    public Trade? Trade { get; private set; }
    public Guid TradingMistakeId { get; private set; }
    public TradingMistake? TradingMistake { get; private set; }
    public MistakeSeverity Severity { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(MistakeSeverity severity, string? notes, DateTimeOffset updatedAt)
    {
        Severity = Guard.Defined(severity, nameof(severity));
        Notes = Guard.Optional(notes);
        UpdatedAt = Guard.Utc(updatedAt);
    }
}
