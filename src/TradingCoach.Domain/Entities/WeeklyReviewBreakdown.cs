using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewBreakdown
{
    private WeeklyReviewBreakdown()
    {
    }

    public WeeklyReviewBreakdown(
        Guid weeklyReviewId,
        WeeklyBreakdownDimension dimension,
        string key,
        string displayName,
        int tradeCount,
        int winningTradeCount,
        int losingTradeCount,
        int breakevenTradeCount,
        decimal netProfitLoss,
        decimal grossProfit,
        decimal grossLoss,
        decimal? winRate,
        decimal? profitFactor,
        decimal? expectancy,
        decimal? averageNetProfitLoss,
        decimal? averageRMultiple,
        decimal? planAdherenceRate,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        Dimension = Guard.Defined(dimension, nameof(dimension));
        Key = Guard.Required(key, nameof(key));
        DisplayName = Guard.Required(displayName, nameof(displayName));
        TradeCount = Guard.NonNegative(tradeCount, nameof(tradeCount));
        WinningTradeCount = Guard.NonNegative(winningTradeCount, nameof(winningTradeCount));
        LosingTradeCount = Guard.NonNegative(losingTradeCount, nameof(losingTradeCount));
        BreakevenTradeCount = Guard.NonNegative(breakevenTradeCount, nameof(breakevenTradeCount));
        NetProfitLoss = Round(netProfitLoss, 2);
        GrossProfit = Round(grossProfit, 2);
        GrossLoss = Round(grossLoss, 2);
        WinRate = Round(winRate, 6);
        ProfitFactor = Round(profitFactor, 6);
        Expectancy = Round(expectancy, 2);
        AverageNetProfitLoss = Round(averageNetProfitLoss, 2);
        AverageRMultiple = Round(averageRMultiple, 6);
        PlanAdherenceRate = Round(planAdherenceRate, 6);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid WeeklyReviewId { get; private set; }
    public WeeklyReview? WeeklyReview { get; private set; }
    public WeeklyBreakdownDimension Dimension { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public int TradeCount { get; private set; }
    public int WinningTradeCount { get; private set; }
    public int LosingTradeCount { get; private set; }
    public int BreakevenTradeCount { get; private set; }
    public decimal NetProfitLoss { get; private set; }
    public decimal GrossProfit { get; private set; }
    public decimal GrossLoss { get; private set; }
    public decimal? WinRate { get; private set; }
    public decimal? ProfitFactor { get; private set; }
    public decimal? Expectancy { get; private set; }
    public decimal? AverageNetProfitLoss { get; private set; }
    public decimal? AverageRMultiple { get; private set; }
    public decimal? PlanAdherenceRate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private static decimal Round(decimal value, int decimals) =>
        decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static decimal? Round(decimal? value, int decimals) =>
        value is null ? null : Round(value.Value, decimals);
}
