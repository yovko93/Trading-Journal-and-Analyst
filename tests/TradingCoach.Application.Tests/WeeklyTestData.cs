using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

internal static class WeeklyTestData
{
    internal static readonly DateTimeOffset Start = new(2026, 7, 27, 13, 30, 0, TimeSpan.Zero);

    internal static WeeklyTradeInput Trade(
        decimal net,
        int sequence = 0,
        decimal? r = null,
        decimal duration = 30m,
        string instrument = "NQ",
        string? contract = "NQU6",
        string? setup = "FVG",
        TradingSession session = TradingSession.NewYorkAm,
        bool followedPlan = true,
        TraderEmotion? emotion = TraderEmotion.Calm,
        TradeDirection direction = TradeDirection.Long,
        Guid? id = null)
    {
        var opened = Start.AddHours(sequence);
        return new(
            id ?? Guid.NewGuid(),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            instrument,
            contract,
            direction,
            session,
            MarketBias.Bullish,
            setup,
            followedPlan,
            opened,
            opened.AddMinutes((double)duration),
            1m,
            1m,
            100m,
            101m,
            net + 2m,
            1m,
            1m,
            net,
            r is null ? null : 100m,
            r,
            duration,
            emotion,
            7,
            8);
    }

    internal static WeeklyStatisticsCalculator Statistics() =>
        new(new WeeklyEquityCurveCalculator());

    internal static WeeklyStatisticsContext Context(string timeZone = "America/New_York") =>
        new(TimeZoneInfo.FindSystemTimeZoneById(timeZone));
}
