using TradingCoach.Domain.Common;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewEquityPoint
{
    private WeeklyReviewEquityPoint()
    {
    }

    public WeeklyReviewEquityPoint(
        Guid weeklyReviewId,
        Guid weeklyReviewTradeSnapshotId,
        int sequence,
        DateTimeOffset timestamp,
        decimal tradeNetProfitLoss,
        decimal cumulativeNetProfitLoss,
        decimal runningPeak,
        decimal drawdown,
        decimal? drawdownPercent,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        WeeklyReviewTradeSnapshotId = Guard.NotEmpty(
            weeklyReviewTradeSnapshotId,
            nameof(weeklyReviewTradeSnapshotId));
        Sequence = sequence > 0 ? sequence : throw new ArgumentOutOfRangeException(nameof(sequence));
        Timestamp = Guard.Utc(timestamp);
        TradeNetProfitLoss = Round(tradeNetProfitLoss, 2);
        CumulativeNetProfitLoss = Round(cumulativeNetProfitLoss, 2);
        RunningPeak = Round(runningPeak, 2);
        Drawdown = Round(drawdown, 2);
        DrawdownPercent = drawdownPercent is null ? null : Round(drawdownPercent.Value, 6);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid WeeklyReviewId { get; private set; }
    public WeeklyReview? WeeklyReview { get; private set; }
    public Guid WeeklyReviewTradeSnapshotId { get; private set; }
    public WeeklyReviewTradeSnapshot? WeeklyReviewTradeSnapshot { get; private set; }
    public int Sequence { get; private set; }
    public DateTimeOffset Timestamp { get; private set; }
    public decimal TradeNetProfitLoss { get; private set; }
    public decimal CumulativeNetProfitLoss { get; private set; }
    public decimal RunningPeak { get; private set; }
    public decimal Drawdown { get; private set; }
    public decimal? DrawdownPercent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private static decimal Round(decimal value, int decimals) =>
        decimal.Round(value, decimals, MidpointRounding.AwayFromZero);
}
