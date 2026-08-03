using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyBreakdownGeneratorTests
{
    private readonly WeeklyBreakdownGenerator _generator = new(WeeklyTestData.Statistics());

    [Fact]
    public void GeneratesEveryConstrainedDimensionAndReconcilesProfitLoss()
    {
        var trades = new[]
        {
            WeeklyTestData.Trade(100m, 0, instrument: "NQ", contract: "NQU6", setup: "FVG", session: TradingSession.NewYorkAm),
            WeeklyTestData.Trade(-40m, 1, instrument: "ES", contract: "ESU6", setup: "Sweep", session: TradingSession.London),
        };

        var result = _generator.Generate(trades, WeeklyTestData.Context());

        result.Select(item => item.Dimension).Distinct().Should().HaveCount(10);
        foreach (var dimension in Enum.GetValues<WeeklyBreakdownDimension>())
        {
            result.Where(item => item.Dimension == dimension).Sum(item => item.NetProfitLoss).Should().Be(60m);
        }
    }

    [Fact]
    public void SetupGroupingIgnoresCaseAndWhitespaceAndUsesUnspecifiedKey()
    {
        var result = _generator.Generate(
            [
                WeeklyTestData.Trade(10m, 0, setup: " FVG "),
                WeeklyTestData.Trade(20m, 1, setup: "fvg"),
                WeeklyTestData.Trade(-5m, 2, setup: null),
            ],
            WeeklyTestData.Context());

        var setup = result.Where(item => item.Dimension == WeeklyBreakdownDimension.Setup).ToArray();
        setup.Should().HaveCount(2);
        setup.Single(item => item.Key == "FVG").TradeCount.Should().Be(2);
        setup.Single(item => item.Key == "UNSPECIFIED").TradeCount.Should().Be(1);
    }

    [Fact]
    public void UsesSelectedTimeZoneForWeekdayAndHours()
    {
        var trade = WeeklyTestData.Trade(10m, 0) with
        {
            OpenedAt = new DateTimeOffset(2026, 7, 28, 1, 30, 0, TimeSpan.Zero),
            ClosedAt = new DateTimeOffset(2026, 7, 28, 2, 45, 0, TimeSpan.Zero),
        };

        var result = _generator.Generate([trade], WeeklyTestData.Context());

        result.Single(item => item.Dimension == WeeklyBreakdownDimension.Weekday).Key.Should().Be("Monday");
        result.Single(item => item.Dimension == WeeklyBreakdownDimension.EntryHour).Key.Should().Be("21");
        result.Single(item => item.Dimension == WeeklyBreakdownDimension.ExitHour).Key.Should().Be("22");
    }

    [Fact]
    public void GroupsDirectionPlanAndEmotion()
    {
        var result = _generator.Generate(
            [WeeklyTestData.Trade(-10m, direction: TradeDirection.Short, followedPlan: false, emotion: TraderEmotion.Fomo)],
            WeeklyTestData.Context());

        result.Single(item => item.Dimension == WeeklyBreakdownDimension.Direction).Key.Should().Be("Short");
        result.Single(item => item.Dimension == WeeklyBreakdownDimension.PlanAdherence).Key.Should().Be("NOT_FOLLOWED");
        result.Single(item => item.Dimension == WeeklyBreakdownDimension.Emotion).Key.Should().Be("FOMO");
    }
}
