using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class Trade
{
    private readonly List<TradeExecution> _executions = [];
    private readonly List<TradeJournalEntry> _journalEntries = [];
    private readonly List<TradeScreenshot> _screenshots = [];
    private readonly List<TradeTag> _tradeTags = [];

    private Trade()
    {
    }

    public Trade(
        Guid tradingAccountId,
        string instrument,
        string? contractSymbol,
        TradeDirection direction,
        DateTimeOffset openedAt,
        decimal? initialStopPrice,
        decimal? plannedTargetPrice,
        decimal? plannedRiskAmount,
        TradingSession session,
        MarketBias higherTimeframeBias,
        bool followedTradingPlan,
        string? setupName,
        string? notes,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        Instrument = Guard.Required(instrument, nameof(instrument)).ToUpperInvariant();
        ContractSymbol = Guard.Optional(contractSymbol)?.ToUpperInvariant();
        Direction = Guard.Defined(direction, nameof(direction));
        Status = TradeStatus.Open;
        OpenedAt = Guard.Utc(openedAt);
        InitialStopPrice = initialStopPrice;
        PlannedTargetPrice = plannedTargetPrice;
        PlannedRiskAmount = plannedRiskAmount is null ? null : Guard.NonNegative(plannedRiskAmount.Value, nameof(plannedRiskAmount));
        Session = Guard.Defined(session, nameof(session));
        HigherTimeframeBias = Guard.Defined(higherTimeframeBias, nameof(higherTimeframeBias));
        FollowedTradingPlan = followedTradingPlan;
        SetupName = Guard.Optional(setupName);
        Notes = Guard.Optional(notes);
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }

    public Guid TradingAccountId { get; private set; }

    public TradingAccount? TradingAccount { get; private set; }

    public string Instrument { get; private set; } = string.Empty;

    public string? ContractSymbol { get; private set; }

    public TradeDirection Direction { get; private set; }

    public TradeStatus Status { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public decimal? InitialStopPrice { get; private set; }

    public decimal? PlannedTargetPrice { get; private set; }

    public decimal? PlannedRiskAmount { get; private set; }

    public decimal? GrossProfitLoss { get; private set; }

    public decimal? NetProfitLoss { get; private set; }

    public decimal? Commission { get; private set; }

    public decimal? Fees { get; private set; }

    public decimal? RMultiple { get; private set; }

    public TradingSession Session { get; private set; }

    public MarketBias HigherTimeframeBias { get; private set; }

    public bool FollowedTradingPlan { get; private set; }

    public string? SetupName { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<TradeExecution> Executions => _executions;

    public IReadOnlyCollection<TradeJournalEntry> JournalEntries => _journalEntries;

    public IReadOnlyCollection<TradeScreenshot> Screenshots => _screenshots;

    public IReadOnlyCollection<TradeTag> TradeTags => _tradeTags;

    public void ChangeDirection(TradeDirection direction, DateTimeOffset updatedAt)
    {
        direction = Guard.Defined(direction, nameof(direction));
        if (_executions.Count > 0 && direction != Direction)
        {
            throw new DomainValidationException("Trade direction cannot change after executions exist.");
        }

        Direction = direction;
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void AddExecution(TradeExecution execution, DateTimeOffset updatedAt)
    {
        ArgumentNullException.ThrowIfNull(execution);
        if (execution.TradeId != Id)
        {
            throw new DomainValidationException("Execution belongs to a different trade.");
        }

        _executions.Add(execution);
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void AddJournalEntry(TradeJournalEntry entry, DateTimeOffset updatedAt)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.TradeId != Id)
        {
            throw new DomainValidationException("Journal entry belongs to a different trade.");
        }

        _journalEntries.Add(entry);
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void Close(
        DateTimeOffset closedAt,
        decimal? grossProfitLoss,
        decimal? netProfitLoss,
        decimal commission,
        decimal fees,
        decimal? rMultiple,
        DateTimeOffset updatedAt)
    {
        var utcClosedAt = Guard.Utc(closedAt);
        if (utcClosedAt < OpenedAt)
        {
            throw new DomainValidationException("ClosedAt cannot precede OpenedAt.");
        }

        ClosedAt = utcClosedAt;
        GrossProfitLoss = grossProfitLoss;
        NetProfitLoss = netProfitLoss;
        Commission = Guard.NonNegative(commission, nameof(commission));
        Fees = Guard.NonNegative(fees, nameof(fees));
        RMultiple = rMultiple;
        Status = TradeStatus.Closed;
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void UpdateCalculatedValues(
        decimal? grossProfitLoss,
        decimal? netProfitLoss,
        decimal commission,
        decimal fees,
        DateTimeOffset updatedAt)
    {
        GrossProfitLoss = grossProfitLoss;
        NetProfitLoss = netProfitLoss;
        Commission = Guard.NonNegative(commission, nameof(commission));
        Fees = Guard.NonNegative(fees, nameof(fees));
        UpdatedAt = Guard.Utc(updatedAt);
    }
}
