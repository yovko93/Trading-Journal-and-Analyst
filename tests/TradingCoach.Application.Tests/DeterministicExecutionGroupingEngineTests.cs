using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class DeterministicExecutionGroupingEngineTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 31, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public void GroupsLongOpenAndFullClose()
    {
        var result = Group(Buy(1, 100m, 2m), Sell(2, 105m, 2m));

        result.Trades.Should().ContainSingle();
        result.Trades[0].Direction.Should().Be(TradeDirection.Long);
        result.Trades[0].ClosedAt.Should().Be(Start.AddMinutes(2));
        result.Trades[0].Fragments.Select(item => item.ExecutionType)
            .Should().Equal(ExecutionType.Entry, ExecutionType.Exit);
    }

    [Fact]
    public void GroupsShortOpenAndFullClose()
    {
        var result = Group(Sell(1, 100m, 3m), Buy(2, 95m, 3m));

        result.Trades.Should().ContainSingle();
        result.Trades[0].Direction.Should().Be(TradeDirection.Short);
        result.Trades[0].Fragments.Select(item => item.ExecutionType)
            .Should().Equal(ExecutionType.Entry, ExecutionType.Exit);
    }

    [Fact]
    public void ClassifiesScaleIn()
    {
        var result = Group(Buy(1, 100m, 1m), Buy(2, 101m, 2m));

        result.Trades[0].Fragments[1].ExecutionType.Should().Be(ExecutionType.ScaleIn);
    }

    [Fact]
    public void ClassifiesScaleOut()
    {
        var result = Group(Buy(1, 100m, 3m), Sell(2, 101m, 1m));

        result.Trades[0].Fragments[1].ExecutionType.Should().Be(ExecutionType.ScaleOut);
        result.Trades[0].ClosedAt.Should().BeNull();
    }

    [Fact]
    public void SupportsMultiplePartialExits()
    {
        var result = Group(
            Buy(1, 100m, 3m),
            Sell(2, 101m, 1m),
            Sell(3, 102m, 1m),
            Sell(4, 103m, 1m));

        result.Trades[0].Fragments.Select(item => item.ExecutionType).Should().Equal(
            ExecutionType.Entry,
            ExecutionType.ScaleOut,
            ExecutionType.ScaleOut,
            ExecutionType.Exit);
    }

    [Fact]
    public void ExactFlattenClosesAtFinalExecution()
    {
        var result = Group(Buy(1, 100m, 4m), Sell(2, 101m, 4m));

        result.Trades[0].ClosedAt.Should().Be(Start.AddMinutes(2));
        result.Trades[0].Fragments.Sum(item => item.Side == ExecutionSide.Buy ? item.Quantity : -item.Quantity)
            .Should().Be(0m);
    }

    [Fact]
    public void SplitsLongToShortReversalWithoutLosingQuantity()
    {
        var result = Group(Buy(1, 100m, 2m), Sell(2, 99m, 5m, commission: 5m, fees: 1m));

        result.Trades.Should().HaveCount(2);
        result.Trades[0].Fragments[^1].Should().Match<GroupedExecutionFragment>(fragment =>
            fragment.ExecutionType == ExecutionType.Exit && fragment.Quantity == 2m);
        result.Trades[1].Direction.Should().Be(TradeDirection.Short);
        result.Trades[1].Fragments[0].Quantity.Should().Be(3m);
        result.Trades.SelectMany(trade => trade.Fragments)
            .Where(fragment => fragment.SourceExecutionKey == "key-NQU6-2")
            .Sum(fragment => fragment.Quantity)
            .Should().Be(5m);
        result.Trades.SelectMany(trade => trade.Fragments)
            .Where(fragment => fragment.SourceExecutionKey == "key-NQU6-2")
            .Sum(fragment => fragment.Commission)
            .Should().Be(5m);
    }

    [Fact]
    public void SplitsShortToLongReversalWithoutLosingQuantity()
    {
        var result = Group(Sell(1, 100m, 3m), Buy(2, 101m, 4m));

        result.Trades.Should().HaveCount(2);
        result.Trades[0].Direction.Should().Be(TradeDirection.Short);
        result.Trades[1].Direction.Should().Be(TradeDirection.Long);
        result.Trades[1].Fragments[0].Quantity.Should().Be(1m);
    }

    [Fact]
    public void OutputOrderingIsDeterministic()
    {
        var first = Group(
            Sell(4, 105m, 1m, contract: "ESU6"),
            Buy(1, 100m, 1m, contract: "NQU6"),
            Buy(3, 104m, 1m, contract: "ESU6"),
            Sell(2, 101m, 1m, contract: "NQU6"));
        var second = Group(
            Sell(2, 101m, 1m, contract: "NQU6"),
            Buy(3, 104m, 1m, contract: "ESU6"),
            Buy(1, 100m, 1m, contract: "NQU6"),
            Sell(4, 105m, 1m, contract: "ESU6"));

        first.Trades.SelectMany(trade => trade.Fragments).Select(fragment => fragment.SourceExecutionKey)
            .Should().Equal(second.Trades.SelectMany(trade => trade.Fragments).Select(fragment => fragment.SourceExecutionKey));
    }

    [Fact]
    public void RejectsExecutionOlderThanExistingProjection()
    {
        var seed = new GroupingSeed(
            Guid.NewGuid(),
            "NQ",
            "NQU6",
            TradeDirection.Long,
            1m,
            Start,
            Start.AddMinutes(10));

        var result = DeterministicExecutionGroupingEngine.Group(
            [Sell(5, 101m, 1m)],
            [seed]);

        result.Trades.Should().BeEmpty();
        result.SkippedExecutions.Should().ContainSingle()
            .Which.ErrorCode.Should().Be("OUT_OF_ORDER_EXECUTION");
    }

    private static DeterministicGroupingPlan Group(params GroupingExecutionInput[] executions) =>
        DeterministicExecutionGroupingEngine.Group(executions);

    private static GroupingExecutionInput Buy(
        int minute,
        decimal price,
        decimal quantity,
        decimal commission = 0m,
        decimal fees = 0m,
        string contract = "NQU6") =>
        Execution(minute, price, quantity, ExecutionSide.Buy, commission, fees, contract);

    private static GroupingExecutionInput Sell(
        int minute,
        decimal price,
        decimal quantity,
        decimal commission = 0m,
        decimal fees = 0m,
        string contract = "NQU6") =>
        Execution(minute, price, quantity, ExecutionSide.Sell, commission, fees, contract);

    private static GroupingExecutionInput Execution(
        int minute,
        decimal price,
        decimal quantity,
        ExecutionSide side,
        decimal commission,
        decimal fees,
        string contract) =>
        new(
            Guid.NewGuid(),
            minute + 1,
            contract.StartsWith("ES", StringComparison.Ordinal) ? "ES" : "NQ",
            contract,
            side,
            price,
            quantity,
            Start.AddMinutes(minute),
            commission,
            fees,
            $"key-{contract}-{minute}");
}
