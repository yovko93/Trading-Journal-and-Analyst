using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public sealed class WeeklyEquityCurveCalculator : IWeeklyEquityCurveCalculator
{
    public IReadOnlyList<WeeklyEquityPointData> Calculate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        decimal? balanceBaseline = null)
    {
        var ordered = trades
            .OrderBy(trade => trade.ClosedAt)
            .ThenBy(trade => trade.OpenedAt)
            .ThenBy(trade => trade.TradeId)
            .ToArray();
        var result = new List<WeeklyEquityPointData>(ordered.Length);
        var cumulative = 0m;
        var runningPeak = 0m;

        for (var index = 0; index < ordered.Length; index++)
        {
            var trade = ordered[index];
            cumulative += trade.NetProfitLoss;
            runningPeak = Math.Max(runningPeak, cumulative);
            var drawdown = cumulative - runningPeak;
            decimal? drawdownPercent = null;
            if (balanceBaseline is > 0m)
            {
                var runningBalancePeak = balanceBaseline.Value + runningPeak;
                if (runningBalancePeak > 0m)
                {
                    drawdownPercent = drawdown / runningBalancePeak;
                }
            }

            result.Add(new(
                trade.TradeId,
                index + 1,
                trade.ClosedAt,
                trade.NetProfitLoss,
                cumulative,
                runningPeak,
                drawdown,
                drawdownPercent));
        }

        return result;
    }
}
