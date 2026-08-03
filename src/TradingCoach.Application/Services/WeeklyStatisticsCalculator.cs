using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public sealed class WeeklyStatisticsCalculator(IWeeklyEquityCurveCalculator equityCalculator)
    : IWeeklyStatisticsCalculator
{
    public WeeklyStatisticsResult Calculate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        WeeklyStatisticsContext context)
    {
        ArgumentNullException.ThrowIfNull(trades);
        ArgumentNullException.ThrowIfNull(context);
        var ordered = trades
            .OrderBy(trade => trade.ClosedAt)
            .ThenBy(trade => trade.OpenedAt)
            .ThenBy(trade => trade.TradeId)
            .ToArray();
        var winners = ordered.Where(trade => trade.NetProfitLoss > 0m).ToArray();
        var losers = ordered.Where(trade => trade.NetProfitLoss < 0m).ToArray();
        var breakeven = ordered.Length - winners.Length - losers.Length;
        var count = ordered.Length;
        var grossProfit = winners.Sum(trade => trade.NetProfitLoss);
        var grossLoss = Math.Abs(losers.Sum(trade => trade.NetProfitLoss));
        var netProfitLoss = ordered.Sum(trade => trade.NetProfitLoss);
        var winRate = Ratio(winners.Length, count);
        var lossRate = Ratio(losers.Length, count);
        var breakevenRate = Ratio(breakeven, count);
        decimal? averageWinner = winners.Length == 0 ? null : winners.Average(trade => trade.NetProfitLoss);
        decimal? averageLoser = losers.Length == 0 ? null : losers.Average(trade => trade.NetProfitLoss);
        var rMultiples = ordered.Where(trade => trade.RMultiple is not null)
            .Select(trade => trade.RMultiple!.Value)
            .Order()
            .ToArray();
        var validDurations = ordered.Where(trade => trade.DurationMinutes >= 0m)
            .Select(trade => trade.DurationMinutes)
            .Order()
            .ToArray();
        var warnings = ordered.Any(trade => trade.DurationMinutes < 0m)
            ? new[] { "One or more trades had a negative duration and were excluded from duration metrics." }
            : [];
        var equity = equityCalculator.Calculate(ordered, context.BalanceBaseline);
        decimal? maximumDrawdown = equity.Count == 0 ? null : Math.Abs(equity.Min(point => point.Drawdown));
        var percentValues = equity.Where(point => point.DrawdownPercent is not null)
            .Select(point => point.DrawdownPercent!.Value)
            .ToArray();
        var (maximumWinningStreak, maximumLosingStreak) = CalculateStreaks(ordered);

        return new(
            count,
            winners.Length,
            losers.Length,
            breakeven,
            grossProfit,
            grossLoss,
            netProfitLoss,
            winRate,
            lossRate,
            breakevenRate,
            averageWinner,
            averageLoser,
            averageWinner is null || averageLoser is null || averageLoser == 0m
                ? null
                : averageWinner / Math.Abs(averageLoser.Value),
            grossLoss > 0m ? grossProfit / grossLoss : null,
            count == 0 ? null : netProfitLoss / count,
            rMultiples.Length == 0 ? null : rMultiples.Average(),
            Median(rMultiples),
            rMultiples.Length == 0 ? null : rMultiples[^1],
            rMultiples.Length == 0 ? null : rMultiples[0],
            maximumDrawdown,
            percentValues.Length == 0 ? null : Math.Abs(percentValues.Min()),
            validDurations.Length == 0 ? null : validDurations.Average(),
            Median(validDurations),
            Ratio(ordered.Count(trade => trade.FollowedTradingPlan), count),
            maximumWinningStreak,
            maximumLosingStreak,
            winners.Length == 0 ? null : winners.Max(trade => trade.NetProfitLoss),
            losers.Length == 0 ? null : losers.Min(trade => trade.NetProfitLoss),
            warnings);
    }

    public static decimal? Median(IReadOnlyList<decimal> sortedValues)
    {
        if (sortedValues.Count == 0)
        {
            return null;
        }

        var middle = sortedValues.Count / 2;
        return sortedValues.Count % 2 == 1
            ? sortedValues[middle]
            : (sortedValues[middle - 1] + sortedValues[middle]) / 2m;
    }

    private static decimal? Ratio(int part, int total) => total == 0 ? null : (decimal)part / total;

    private static (int Winning, int Losing) CalculateStreaks(IEnumerable<WeeklyTradeInput> trades)
    {
        var currentWinning = 0;
        var currentLosing = 0;
        var maximumWinning = 0;
        var maximumLosing = 0;
        foreach (var trade in trades)
        {
            if (trade.NetProfitLoss > 0m)
            {
                currentWinning++;
                currentLosing = 0;
                maximumWinning = Math.Max(maximumWinning, currentWinning);
            }
            else if (trade.NetProfitLoss < 0m)
            {
                currentLosing++;
                currentWinning = 0;
                maximumLosing = Math.Max(maximumLosing, currentLosing);
            }
            else
            {
                currentWinning = 0;
                currentLosing = 0;
            }
        }

        return (maximumWinning, maximumLosing);
    }
}
