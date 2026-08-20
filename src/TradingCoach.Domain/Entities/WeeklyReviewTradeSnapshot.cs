using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewTradeSnapshot
{
    private WeeklyReviewTradeSnapshot()
    {
    }

    public WeeklyReviewTradeSnapshot(
        Guid weeklyReviewId,
        Guid tradeId,
        Guid tradingAccountId,
        string instrument,
        string? contractSymbol,
        TradeDirection direction,
        TradingSession session,
        MarketBias higherTimeframeBias,
        string? setupName,
        bool followedTradingPlan,
        DateTimeOffset openedAt,
        DateTimeOffset closedAt,
        decimal enteredQuantity,
        decimal exitedQuantity,
        decimal? averageEntryPrice,
        decimal? averageExitPrice,
        decimal grossProfitLoss,
        decimal commission,
        decimal fees,
        decimal netProfitLoss,
        decimal? plannedRiskAmount,
        decimal? rMultiple,
        decimal durationMinutes,
        TraderEmotion? primaryEmotion,
        int? confidenceScore,
        int? disciplineScore,
        DateTimeOffset createdAt,
        string? tagsJson = null,
        string? mistakesJson = null,
        string? notes = null,
        bool notesTruncated = false,
        string? journalExcerpt = null,
        bool journalExcerptTruncated = false,
        string? classificationNotes = null,
        bool classificationNotesTruncated = false,
        string? setupDescription = null,
        bool setupDescriptionTruncated = false)
    {
        Id = Guid.NewGuid();
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        Instrument = Guard.Required(instrument, nameof(instrument)).ToUpperInvariant();
        ContractSymbol = Guard.Optional(contractSymbol)?.ToUpperInvariant();
        Direction = Guard.Defined(direction, nameof(direction));
        Session = Guard.Defined(session, nameof(session));
        HigherTimeframeBias = Guard.Defined(higherTimeframeBias, nameof(higherTimeframeBias));
        SetupName = Guard.Optional(setupName);
        FollowedTradingPlan = followedTradingPlan;
        OpenedAt = Guard.Utc(openedAt);
        ClosedAt = Guard.Utc(closedAt);
        EnteredQuantity = Round(Guard.NonNegative(enteredQuantity, nameof(enteredQuantity)), 4);
        ExitedQuantity = Round(Guard.NonNegative(exitedQuantity, nameof(exitedQuantity)), 4);
        AverageEntryPrice = Round(averageEntryPrice, 6);
        AverageExitPrice = Round(averageExitPrice, 6);
        GrossProfitLoss = Round(grossProfitLoss, 2);
        Commission = Round(Guard.NonNegative(commission, nameof(commission)), 2);
        Fees = Round(Guard.NonNegative(fees, nameof(fees)), 2);
        NetProfitLoss = Round(netProfitLoss, 2);
        PlannedRiskAmount = Round(plannedRiskAmount, 2);
        RMultiple = Round(rMultiple, 6);
        DurationMinutes = Round(Guard.NonNegative(durationMinutes, nameof(durationMinutes)), 4);
        PrimaryEmotion = primaryEmotion is null ? null : Guard.Defined(primaryEmotion.Value, nameof(primaryEmotion));
        ConfidenceScore = Guard.Score(confidenceScore, 1, 10, nameof(confidenceScore));
        DisciplineScore = Guard.Score(disciplineScore, 1, 10, nameof(disciplineScore));
        CreatedAt = Guard.Utc(createdAt);
        TagsJson = Guard.Optional(tagsJson);
        MistakesJson = Guard.Optional(mistakesJson);
        Notes = Guard.Optional(notes);
        NotesTruncated = notesTruncated;
        JournalExcerpt = Guard.Optional(journalExcerpt);
        JournalExcerptTruncated = journalExcerptTruncated;
        ClassificationNotes = Guard.Optional(classificationNotes);
        ClassificationNotesTruncated = classificationNotesTruncated;
        SetupDescription = Guard.Optional(setupDescription);
        SetupDescriptionTruncated = setupDescriptionTruncated;
    }

    public Guid Id { get; private set; }
    public Guid WeeklyReviewId { get; private set; }
    public WeeklyReview? WeeklyReview { get; private set; }
    public Guid TradeId { get; private set; }
    public Trade? Trade { get; private set; }
    public Guid TradingAccountId { get; private set; }
    public string Instrument { get; private set; } = string.Empty;
    public string? ContractSymbol { get; private set; }
    public TradeDirection Direction { get; private set; }
    public TradingSession Session { get; private set; }
    public MarketBias HigherTimeframeBias { get; private set; }
    public string? SetupName { get; private set; }
    public bool FollowedTradingPlan { get; private set; }
    public DateTimeOffset OpenedAt { get; private set; }
    public DateTimeOffset ClosedAt { get; private set; }
    public decimal EnteredQuantity { get; private set; }
    public decimal ExitedQuantity { get; private set; }
    public decimal? AverageEntryPrice { get; private set; }
    public decimal? AverageExitPrice { get; private set; }
    public decimal GrossProfitLoss { get; private set; }
    public decimal Commission { get; private set; }
    public decimal Fees { get; private set; }
    public decimal NetProfitLoss { get; private set; }
    public decimal? PlannedRiskAmount { get; private set; }
    public decimal? RMultiple { get; private set; }
    public decimal DurationMinutes { get; private set; }
    public TraderEmotion? PrimaryEmotion { get; private set; }
    public int? ConfidenceScore { get; private set; }
    public int? DisciplineScore { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? TagsJson { get; private set; }
    public string? MistakesJson { get; private set; }
    public string? Notes { get; private set; }
    public bool NotesTruncated { get; private set; }
    public string? JournalExcerpt { get; private set; }
    public bool JournalExcerptTruncated { get; private set; }
    public string? ClassificationNotes { get; private set; }
    public bool ClassificationNotesTruncated { get; private set; }
    public string? SetupDescription { get; private set; }
    public bool SetupDescriptionTruncated { get; private set; }

    private static decimal Round(decimal value, int decimals) =>
        decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static decimal? Round(decimal? value, int decimals) =>
        value is null ? null : Round(value.Value, decimals);
}
