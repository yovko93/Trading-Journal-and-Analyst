using FluentAssertions;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyEquityCurveCalculatorTests
{
    private readonly WeeklyEquityCurveCalculator _calculator = new();

    [Fact]
    public void CalculatesDrawdownAfterNewEquityPeak()
    {
        var result = _calculator.Calculate(
            [WeeklyTestData.Trade(100m, 0), WeeklyTestData.Trade(-40m, 1), WeeklyTestData.Trade(80m, 2), WeeklyTestData.Trade(-60m, 3)]);

        result.Select(point => point.CumulativeNetProfitLoss).Should().Equal(100m, 60m, 140m, 80m);
        result.Select(point => point.Drawdown).Should().Equal(0m, -40m, 0m, -60m);
        result.Select(point => point.Sequence).Should().Equal(1, 2, 3, 4);
    }

    [Fact]
    public void AllLossWeekUsesZeroAsInitialPeak()
    {
        var result = _calculator.Calculate([WeeklyTestData.Trade(-10m, 0), WeeklyTestData.Trade(-20m, 1)]);

        result.Select(point => point.Drawdown).Should().Equal(-10m, -30m);
        result.All(point => point.RunningPeak == 0m).Should().BeTrue();
    }

    [Fact]
    public void AllWinWeekHasNoDrawdown()
    {
        _calculator.Calculate([WeeklyTestData.Trade(10m, 0), WeeklyTestData.Trade(20m, 1)])
            .Should().OnlyContain(point => point.Drawdown == 0m);
    }

    [Fact]
    public void PercentageIsNullWithoutReliableBalanceBaseline()
    {
        _calculator.Calculate([WeeklyTestData.Trade(-10m)])
            .Should().OnlyContain(point => point.DrawdownPercent == null);
    }
}
