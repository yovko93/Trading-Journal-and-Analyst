using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.Importing;

namespace TradingCoach.Application.Tests;

public sealed class TradeStatisticsCalculatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 31, 13, 30, 0, TimeSpan.Zero);
    private readonly TradeStatisticsCalculator _calculator =
        new(new FuturesContractSpecificationProvider());

    [Fact]
    public void CalculatesWeightedAverageEntry()
    {
        var result = _calculator.Calculate(
            "NQ",
            TradeDirection.Long,
            [Entry(100m, 2m, 0), ScaleIn(110m, 1m, 1)]);

        result.AverageEntryPrice.Should().BeApproximately(103.333333m, 0.000001m);
        result.EnteredQuantity.Should().Be(3m);
    }

    [Fact]
    public void CalculatesWeightedAverageExit()
    {
        var result = _calculator.Calculate(
            "NQ",
            TradeDirection.Long,
            [Entry(100m, 3m, 0), ScaleOut(105m, 1m, 1), Exit(110m, 2m, 2)]);

        result.AverageExitPrice.Should().BeApproximately(108.333333m, 0.000001m);
        result.ExitedQuantity.Should().Be(3m);
    }

    [Theory]
    [InlineData("NQ", 20)]
    [InlineData("MNQ", 2)]
    [InlineData("ES", 50)]
    [InlineData("MES", 5)]
    [InlineData("YM", 5)]
    [InlineData("MYM", 0.5)]
    public void UsesConfiguredFuturesPointValue(string instrument, decimal expectedProfit)
    {
        var result = _calculator.Calculate(
            instrument,
            TradeDirection.Long,
            [Entry(100m, 1m, 0), Exit(101m, 1m, 1)]);

        result.GrossProfitLoss.Should().Be(expectedProfit);
    }

    [Fact]
    public void CalculatesShortProfitLoss()
    {
        var result = _calculator.Calculate(
            "NQ",
            TradeDirection.Short,
            [Entry(100m, 2m, 0, ExecutionSide.Sell), Exit(98m, 2m, 1, ExecutionSide.Buy)]);

        result.GrossProfitLoss.Should().Be(80m);
    }

    [Fact]
    public void SubtractsCommissionAndFeesFromNetProfitLoss()
    {
        var result = _calculator.Calculate(
            "NQ",
            TradeDirection.Long,
            [Entry(100m, 1m, 0, commission: 1.25m, fees: 0.25m),
             Exit(101m, 1m, 1, commission: 1.25m, fees: 0.25m)]);

        result.GrossProfitLoss.Should().Be(20m);
        result.NetProfitLoss.Should().Be(17m);
    }

    [Fact]
    public void UnknownInstrumentDoesNotInventProfitLoss()
    {
        var result = _calculator.Calculate(
            "RTY",
            TradeDirection.Long,
            [Entry(100m, 1m, 0), Exit(101m, 1m, 1)]);

        result.GrossProfitLoss.Should().BeNull();
        result.NetProfitLoss.Should().BeNull();
    }

    [Fact]
    public void CalculatesMultiplePartialExitsUsingAverageOpenCost()
    {
        var result = _calculator.Calculate(
            "NQ",
            TradeDirection.Long,
            [Entry(100m, 2m, 0), ScaleOut(101m, 1m, 1), Exit(102m, 1m, 2)]);

        result.GrossProfitLoss.Should().Be(60m);
        result.OpenQuantity.Should().Be(0m);
    }

    private static TradeCalculationExecution Entry(
        decimal price,
        decimal quantity,
        int minute,
        ExecutionSide side = ExecutionSide.Buy,
        decimal commission = 0m,
        decimal fees = 0m) =>
        new(side, ExecutionType.Entry, price, quantity, commission, fees, Start.AddMinutes(minute));

    private static TradeCalculationExecution ScaleIn(decimal price, decimal quantity, int minute) =>
        new(ExecutionSide.Buy, ExecutionType.ScaleIn, price, quantity, 0m, 0m, Start.AddMinutes(minute));

    private static TradeCalculationExecution ScaleOut(decimal price, decimal quantity, int minute) =>
        new(ExecutionSide.Sell, ExecutionType.ScaleOut, price, quantity, 0m, 0m, Start.AddMinutes(minute));

    private static TradeCalculationExecution Exit(
        decimal price,
        decimal quantity,
        int minute,
        ExecutionSide side = ExecutionSide.Sell,
        decimal commission = 0m,
        decimal fees = 0m) =>
        new(side, ExecutionType.Exit, price, quantity, commission, fees, Start.AddMinutes(minute));
}
