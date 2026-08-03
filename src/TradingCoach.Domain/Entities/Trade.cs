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
    private readonly List<TradeMistake> _tradeMistakes = [];
    private readonly List<TradeChangeAudit> _changeAudits = [];
    private readonly List<WeeklyReviewTradeSnapshot> _weeklyReviewSnapshots = [];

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
        ReviewStatus = TradeReviewStatus.Unreviewed;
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
        MetadataVersion = Guid.NewGuid();
    }

    public Guid Id { get; private set; }

    public Guid TradingAccountId { get; private set; }

    public TradingAccount? TradingAccount { get; private set; }

    public string Instrument { get; private set; } = string.Empty;

    public string? ContractSymbol { get; private set; }

    public TradeDirection Direction { get; private set; }

    public TradeStatus Status { get; private set; }

    public TradeReviewStatus ReviewStatus { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public DateTimeOffset? FrozenAt { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ClassificationUpdatedAt { get; private set; }

    public Guid MetadataVersion { get; private set; }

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

    public Guid? TradingSetupId { get; private set; }

    public TradingSetup? TradingSetup { get; private set; }

    public string? Notes { get; private set; }

    public string? ClassificationNotes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<TradeExecution> Executions => _executions;

    public IReadOnlyCollection<TradeJournalEntry> JournalEntries => _journalEntries;

    public IReadOnlyCollection<TradeScreenshot> Screenshots => _screenshots;

    public IReadOnlyCollection<TradeTag> TradeTags => _tradeTags;

    public IReadOnlyCollection<TradeMistake> TradeMistakes => _tradeMistakes;

    public IReadOnlyCollection<TradeChangeAudit> ChangeAudits => _changeAudits;

    public IReadOnlyCollection<WeeklyReviewTradeSnapshot> WeeklyReviewSnapshots => _weeklyReviewSnapshots;

    public bool ApplyClassification(
        Guid? tradingSetupId,
        string? setupName,
        TradingSession session,
        MarketBias higherTimeframeBias,
        bool followedTradingPlan,
        decimal? plannedRiskAmount,
        decimal? initialStopPrice,
        decimal? plannedTargetPrice,
        string? notes,
        string? classificationNotes,
        TradeReviewStatus reviewStatus,
        Guid userId,
        DateTimeOffset updatedAt)
    {
        EnsureNotFrozen();
        session = Guard.Defined(session, nameof(session));
        higherTimeframeBias = Guard.Defined(higherTimeframeBias, nameof(higherTimeframeBias));
        reviewStatus = Guard.Defined(reviewStatus, nameof(reviewStatus));
        ValidateOrdinaryTransition(ReviewStatus, reviewStatus);
        if (reviewStatus == TradeReviewStatus.Frozen)
        {
            throw new DomainValidationException("Use the explicit freeze operation to freeze a trade.");
        }

        if (plannedRiskAmount is < 0)
        {
            throw new DomainValidationException("Planned risk amount cannot be negative.");
        }

        if (initialStopPrice is <= 0)
        {
            throw new DomainValidationException("Initial stop price must be positive.");
        }

        if (plannedTargetPrice is <= 0)
        {
            throw new DomainValidationException("Planned target price must be positive.");
        }

        var cleanSetupName = Guard.Optional(setupName);
        var cleanNotes = Guard.Optional(notes);
        var cleanClassificationNotes = Guard.Optional(classificationNotes);
        var changed = TradingSetupId != tradingSetupId
            || SetupName != cleanSetupName
            || Session != session
            || HigherTimeframeBias != higherTimeframeBias
            || FollowedTradingPlan != followedTradingPlan
            || PlannedRiskAmount != plannedRiskAmount
            || InitialStopPrice != initialStopPrice
            || PlannedTargetPrice != plannedTargetPrice
            || Notes != cleanNotes
            || ClassificationNotes != cleanClassificationNotes
            || ReviewStatus != reviewStatus;
        if (!changed)
        {
            return false;
        }

        TradingSetupId = tradingSetupId;
        SetupName = cleanSetupName;
        Session = session;
        HigherTimeframeBias = higherTimeframeBias;
        FollowedTradingPlan = followedTradingPlan;
        PlannedRiskAmount = plannedRiskAmount;
        InitialStopPrice = initialStopPrice;
        PlannedTargetPrice = plannedTargetPrice;
        Notes = cleanNotes;
        ClassificationNotes = cleanClassificationNotes;
        SetReviewStatus(reviewStatus, userId, updatedAt);
        TouchClassification(updatedAt);
        return true;
    }

    public void Freeze(Guid userId, DateTimeOffset frozenAt)
    {
        Guard.NotEmpty(userId, nameof(userId));
        if (ReviewStatus != TradeReviewStatus.Reviewed)
        {
            throw new DomainValidationException("Only a reviewed trade can be frozen.");
        }

        var utc = Guard.Utc(frozenAt);
        ReviewStatus = TradeReviewStatus.Frozen;
        FrozenAt = utc;
        TouchClassification(utc);
    }

    public void Unfreeze(string reason, Guid userId, DateTimeOffset unfrozenAt)
    {
        var cleanReason = Guard.Required(reason, nameof(reason));
        if (cleanReason.Length is < 10 or > 500)
        {
            throw new DomainValidationException("Unfreeze reason must be between 10 and 500 characters.");
        }

        Guard.NotEmpty(userId, nameof(userId));
        if (ReviewStatus != TradeReviewStatus.Frozen)
        {
            throw new DomainValidationException("Only a frozen trade can be unfrozen.");
        }

        var utc = Guard.Utc(unfrozenAt);
        ReviewStatus = TradeReviewStatus.Reviewed;
        ReviewedAt = utc;
        ReviewedByUserId = userId;
        FrozenAt = null;
        TouchClassification(utc);
    }

    public bool CorrectLogicalMetadata(string instrument, string? contractSymbol, DateTimeOffset correctedAt)
    {
        EnsureNotFrozen();
        var cleanInstrument = Guard.Required(instrument, nameof(instrument)).ToUpperInvariant();
        var cleanContract = Guard.Optional(contractSymbol)?.ToUpperInvariant();
        if (Instrument == cleanInstrument && ContractSymbol == cleanContract)
        {
            return false;
        }

        Instrument = cleanInstrument;
        ContractSymbol = cleanContract;
        TouchClassification(correctedAt);
        return true;
    }

    public void AddTag(TradeTag tradeTag)
    {
        ArgumentNullException.ThrowIfNull(tradeTag);
        if (tradeTag.TradeId != Id || _tradeTags.Any(value => value.TagId == tradeTag.TagId))
        {
            throw new DomainValidationException("Tag is invalid or already assigned to this trade.");
        }

        _tradeTags.Add(tradeTag);
    }

    public void RemoveTag(Guid tagId) => _tradeTags.RemoveAll(value => value.TagId == tagId);

    public void AddMistake(TradeMistake tradeMistake)
    {
        ArgumentNullException.ThrowIfNull(tradeMistake);
        if (tradeMistake.TradeId != Id || _tradeMistakes.Any(value => value.TradingMistakeId == tradeMistake.TradingMistakeId))
        {
            throw new DomainValidationException("Mistake is invalid or already assigned to this trade.");
        }

        _tradeMistakes.Add(tradeMistake);
    }

    public void RemoveMistake(Guid mistakeId) =>
        _tradeMistakes.RemoveAll(value => value.TradingMistakeId == mistakeId);

    public void TouchUserMetadata(DateTimeOffset updatedAt)
    {
        EnsureNotFrozen();
        TouchClassification(updatedAt);
    }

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

    private void EnsureNotFrozen()
    {
        if (ReviewStatus == TradeReviewStatus.Frozen)
        {
            throw new DomainValidationException("Frozen trades must be explicitly unfrozen before editing.");
        }
    }

    private void TouchClassification(DateTimeOffset updatedAt)
    {
        var utc = Guard.Utc(updatedAt);
        ClassificationUpdatedAt = utc;
        UpdatedAt = utc;
        MetadataVersion = Guid.NewGuid();
    }

    private void SetReviewStatus(TradeReviewStatus status, Guid userId, DateTimeOffset updatedAt)
    {
        if (ReviewStatus == status)
        {
            return;
        }

        ReviewStatus = status;
        if (status == TradeReviewStatus.Reviewed)
        {
            ReviewedAt = Guard.Utc(updatedAt);
            ReviewedByUserId = Guard.NotEmpty(userId, nameof(userId));
        }
        else
        {
            ReviewedAt = null;
            ReviewedByUserId = null;
        }
    }

    private static void ValidateOrdinaryTransition(TradeReviewStatus current, TradeReviewStatus target)
    {
        if (current == target)
        {
            return;
        }

        var valid = (current, target) switch
        {
            (TradeReviewStatus.Unreviewed, TradeReviewStatus.InReview) => true,
            (TradeReviewStatus.Unreviewed, TradeReviewStatus.Reviewed) => true,
            (TradeReviewStatus.InReview, TradeReviewStatus.Reviewed) => true,
            (TradeReviewStatus.Reviewed, TradeReviewStatus.InReview) => true,
            _ => false,
        };
        if (!valid)
        {
            throw new DomainValidationException($"Invalid trade review transition from {current} to {target}.");
        }
    }
}
