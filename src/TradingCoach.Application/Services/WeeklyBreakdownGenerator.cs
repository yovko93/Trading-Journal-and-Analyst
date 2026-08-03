using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using System.Globalization;

namespace TradingCoach.Application.Services;

public sealed class WeeklyBreakdownGenerator(IWeeklyStatisticsCalculator statisticsCalculator)
    : IWeeklyBreakdownGenerator
{
    private static readonly WeeklyBreakdownDimension[] Dimensions =
    [
        WeeklyBreakdownDimension.Instrument,
        WeeklyBreakdownDimension.Contract,
        WeeklyBreakdownDimension.Setup,
        WeeklyBreakdownDimension.Session,
        WeeklyBreakdownDimension.Weekday,
        WeeklyBreakdownDimension.EntryHour,
        WeeklyBreakdownDimension.ExitHour,
        WeeklyBreakdownDimension.Direction,
        WeeklyBreakdownDimension.PlanAdherence,
        WeeklyBreakdownDimension.Emotion,
    ];

    public IReadOnlyList<WeeklyReviewBreakdownData> Generate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        WeeklyStatisticsContext context)
    {
        var buckets = Dimensions
            .SelectMany(dimension => trades.Select(trade => CreateBucket(dimension, trade, context.TimeZone)))
            .GroupBy(bucket => (bucket.Dimension, bucket.Key))
            .OrderBy(group => group.Key.Dimension)
            .ThenBy(group => group.Key.Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var groupTrades = group.Select(bucket => bucket.Trade).ToArray();
                var statistics = statisticsCalculator.Calculate(groupTrades, context);
                return new WeeklyReviewBreakdownData(
                    group.Key.Dimension,
                    group.Key.Key,
                    group.Select(bucket => bucket.DisplayName).Order(StringComparer.Ordinal).First(),
                    statistics.TradeCount,
                    statistics.WinningTradeCount,
                    statistics.LosingTradeCount,
                    statistics.BreakevenTradeCount,
                    statistics.NetProfitLoss,
                    statistics.GrossProfit,
                    statistics.GrossLoss,
                    statistics.WinRate,
                    statistics.ProfitFactor,
                    statistics.Expectancy,
                    statistics.TradeCount == 0
                        ? null
                        : statistics.NetProfitLoss / statistics.TradeCount,
                    statistics.AverageRMultiple,
                    statistics.PlanAdherenceRate,
                    groupTrades.Select(trade => trade.TradeId).Order().ToArray());
            })
            .ToArray();
        return buckets;
    }

    private static Bucket CreateBucket(
        WeeklyBreakdownDimension dimension,
        WeeklyTradeInput trade,
        TimeZoneInfo timeZone)
    {
        var localEntry = TimeZoneInfo.ConvertTime(trade.OpenedAt, timeZone);
        var localExit = TimeZoneInfo.ConvertTime(trade.ClosedAt, timeZone);
        var (key, displayName) = dimension switch
        {
            WeeklyBreakdownDimension.Instrument => Normalize(trade.Instrument),
            WeeklyBreakdownDimension.Contract => Normalize(trade.ContractSymbol),
            WeeklyBreakdownDimension.Setup => Normalize(trade.SetupName),
            WeeklyBreakdownDimension.Session => (trade.Session.ToString(), trade.Session.ToString()),
            WeeklyBreakdownDimension.Weekday => (localEntry.DayOfWeek.ToString(), localEntry.DayOfWeek.ToString()),
            WeeklyBreakdownDimension.EntryHour => (
                localEntry.Hour.ToString("00", CultureInfo.InvariantCulture),
                $"{localEntry.Hour.ToString("00", CultureInfo.InvariantCulture)}:00"),
            WeeklyBreakdownDimension.ExitHour => (
                localExit.Hour.ToString("00", CultureInfo.InvariantCulture),
                $"{localExit.Hour.ToString("00", CultureInfo.InvariantCulture)}:00"),
            WeeklyBreakdownDimension.Direction => (trade.Direction.ToString(), trade.Direction.ToString()),
            WeeklyBreakdownDimension.PlanAdherence => trade.FollowedTradingPlan
                ? ("FOLLOWED", "Followed")
                : ("NOT_FOLLOWED", "Not followed"),
            WeeklyBreakdownDimension.Emotion => trade.PrimaryEmotion is null
                ? ("UNSPECIFIED", "Unspecified")
                : (trade.PrimaryEmotion.Value.ToString().ToUpperInvariant(), trade.PrimaryEmotion.Value.ToString()),
            _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
        };
        return new(dimension, key, displayName, trade);
    }

    private static (string Key, string DisplayName) Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ("UNSPECIFIED", "Unspecified");
        }

        var displayName = value.Trim();
        return (displayName.ToUpperInvariant(), displayName);
    }

    private sealed record Bucket(
        WeeklyBreakdownDimension Dimension,
        string Key,
        string DisplayName,
        WeeklyTradeInput Trade);
}
