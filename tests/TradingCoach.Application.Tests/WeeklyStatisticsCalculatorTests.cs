using FluentAssertions;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyStatisticsCalculatorTests
{
    private readonly WeeklyStatisticsCalculator _calculator = WeeklyTestData.Statistics();

    [Fact]
    public void EmptyWeekReturnsZeroCountsAndNullableRates()
    {
        var result = _calculator.Calculate([], WeeklyTestData.Context());

        result.TradeCount.Should().Be(0);
        result.NetProfitLoss.Should().Be(0m);
        result.WinRate.Should().BeNull();
        result.ProfitFactor.Should().BeNull();
        result.Expectancy.Should().BeNull();
    }

    [Theory]
    [InlineData(100, 1, 0, 0)]
    [InlineData(-100, 0, 1, 0)]
    [InlineData(0, 0, 0, 1)]
    public void ClassifiesUsingNetProfitLoss(decimal net, int wins, int losses, int breakeven)
    {
        var result = _calculator.Calculate([WeeklyTestData.Trade(net)], WeeklyTestData.Context());

        result.WinningTradeCount.Should().Be(wins);
        result.LosingTradeCount.Should().Be(losses);
        result.BreakevenTradeCount.Should().Be(breakeven);
    }

    [Fact]
    public void CalculatesRatesAndNetDistributionMetrics()
    {
        var result = _calculator.Calculate(
            [WeeklyTestData.Trade(100m), WeeklyTestData.Trade(-40m), WeeklyTestData.Trade(0m)],
            WeeklyTestData.Context());

        result.WinRate.Should().Be(1m / 3m);
        result.LossRate.Should().Be(1m / 3m);
        result.BreakevenRate.Should().Be(1m / 3m);
        result.GrossProfit.Should().Be(100m);
        result.GrossLoss.Should().Be(40m);
        result.NetProfitLoss.Should().Be(60m);
        result.AverageWinner.Should().Be(100m);
        result.AverageLoser.Should().Be(-40m);
        result.PayoffRatio.Should().Be(2.5m);
        result.ProfitFactor.Should().Be(2.5m);
        result.Expectancy.Should().Be(20m);
    }

    [Fact]
    public void ProfitFactorIsNullWithoutLossesRatherThanInfinity()
    {
        var result = _calculator.Calculate([WeeklyTestData.Trade(100m)], WeeklyTestData.Context());

        result.ProfitFactor.Should().BeNull();
    }

    [Fact]
    public void CalculatesRMetricsWithoutTreatingMissingValuesAsZero()
    {
        var result = _calculator.Calculate(
            [
                WeeklyTestData.Trade(10m, r: -1m),
                WeeklyTestData.Trade(10m, r: 1m),
                WeeklyTestData.Trade(10m, r: 4m),
                WeeklyTestData.Trade(10m, r: null),
            ],
            WeeklyTestData.Context());

        result.AverageRMultiple.Should().Be(4m / 3m);
        result.MedianRMultiple.Should().Be(1m);
        result.BestRMultiple.Should().Be(4m);
        result.WorstRMultiple.Should().Be(-1m);
    }

    [Fact]
    public void MedianUsesArithmeticMeanForEvenCounts()
    {
        WeeklyStatisticsCalculator.Median([-2m, 1m, 3m, 8m]).Should().Be(2m);
    }

    [Fact]
    public void CalculatesAverageAndMedianDurations()
    {
        var result = _calculator.Calculate(
            [WeeklyTestData.Trade(1m, duration: 10m), WeeklyTestData.Trade(1m, duration: 20m), WeeklyTestData.Trade(1m, duration: 90m)],
            WeeklyTestData.Context());

        result.AverageTradeDurationMinutes.Should().Be(40m);
        result.MedianTradeDurationMinutes.Should().Be(20m);
    }

    [Fact]
    public void NegativeDurationIsExcludedWithWarning()
    {
        var result = _calculator.Calculate(
            [WeeklyTestData.Trade(1m, duration: -10m), WeeklyTestData.Trade(1m, duration: 20m)],
            WeeklyTestData.Context());

        result.AverageTradeDurationMinutes.Should().Be(20m);
        result.Warnings.Should().ContainSingle().Which.Should().Contain("negative duration");
    }

    [Fact]
    public void CalculatesPlanAdherenceAndLargestTrades()
    {
        var result = _calculator.Calculate(
            [WeeklyTestData.Trade(200m, followedPlan: true), WeeklyTestData.Trade(-80m, followedPlan: false)],
            WeeklyTestData.Context());

        result.PlanAdherenceRate.Should().Be(0.5m);
        result.LargestWinner.Should().Be(200m);
        result.LargestLoser.Should().Be(-80m);
    }

    [Fact]
    public void CalculatesStreaksAndBreakevenResetsBoth()
    {
        var result = _calculator.Calculate(
            [
                WeeklyTestData.Trade(10m, 0),
                WeeklyTestData.Trade(20m, 1),
                WeeklyTestData.Trade(0m, 2),
                WeeklyTestData.Trade(-1m, 3),
                WeeklyTestData.Trade(-2m, 4),
                WeeklyTestData.Trade(-3m, 5),
            ],
            WeeklyTestData.Context());

        result.MaximumWinningStreak.Should().Be(2);
        result.MaximumLosingStreak.Should().Be(3);
    }

    [Fact]
    public void ProducesSameMetricsRegardlessOfInputOrder()
    {
        var trades = new[] { WeeklyTestData.Trade(10m, 0), WeeklyTestData.Trade(-5m, 1), WeeklyTestData.Trade(3m, 2) };

        var first = _calculator.Calculate(trades, WeeklyTestData.Context());
        var second = _calculator.Calculate(trades.Reverse().ToArray(), WeeklyTestData.Context());

        second.Should().BeEquivalentTo(first);
    }
}
