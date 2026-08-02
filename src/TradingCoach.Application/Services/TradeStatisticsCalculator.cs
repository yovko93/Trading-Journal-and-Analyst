using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class TradeStatisticsCalculator(IFuturesContractSpecificationProvider specifications)
{
    public TradeStatistics Calculate(
        string instrument,
        TradeDirection direction,
        IReadOnlyCollection<TradeCalculationExecution> executions)
    {
        var entries = executions.Where(execution =>
            execution.ExecutionType is ExecutionType.Entry or ExecutionType.ScaleIn).ToArray();
        var exits = executions.Where(execution =>
            execution.ExecutionType is ExecutionType.Exit
                or ExecutionType.ScaleOut
                or ExecutionType.StopLoss
                or ExecutionType.TakeProfit).ToArray();
        var enteredQuantity = entries.Sum(execution => execution.Quantity);
        var exitedQuantity = exits.Sum(execution => execution.Quantity);
        var averageEntry = WeightedAverage(entries);
        var averageExit = WeightedAverage(exits);
        var commission = executions.Sum(execution => execution.Commission);
        var fees = executions.Sum(execution => execution.Fees);
        var specification = specifications.GetSpecification(instrument);
        decimal? gross = specification is null
            ? null
            : CalculateRealizedProfitLoss(direction, executions, specification.UsdPerPoint);

        return new(
            averageEntry,
            averageExit,
            enteredQuantity,
            exitedQuantity,
            Math.Max(0m, enteredQuantity - exitedQuantity),
            commission,
            fees,
            gross,
            gross is null ? null : gross - commission - fees,
            executions.Count);
    }

    private static decimal? WeightedAverage(IReadOnlyCollection<TradeCalculationExecution> executions)
    {
        var totalQuantity = executions.Sum(execution => execution.Quantity);
        return totalQuantity == 0m
            ? null
            : executions.Sum(execution => execution.Price * execution.Quantity) / totalQuantity;
    }

    private static decimal CalculateRealizedProfitLoss(
        TradeDirection direction,
        IReadOnlyCollection<TradeCalculationExecution> executions,
        decimal valuePerPoint)
    {
        var openQuantity = 0m;
        var averageOpenPrice = 0m;
        var realized = 0m;
        foreach (var execution in executions
                     .OrderBy(item => item.ExecutedAt)
                     .ThenBy(item => item.ExecutionType))
        {
            if (execution.ExecutionType is ExecutionType.Entry or ExecutionType.ScaleIn)
            {
                averageOpenPrice = ((averageOpenPrice * openQuantity)
                    + (execution.Price * execution.Quantity))
                    / (openQuantity + execution.Quantity);
                openQuantity += execution.Quantity;
                continue;
            }

            if (execution.ExecutionType is not (ExecutionType.Exit
                or ExecutionType.ScaleOut
                or ExecutionType.StopLoss
                or ExecutionType.TakeProfit))
            {
                continue;
            }

            var priceDifference = direction == TradeDirection.Long
                ? execution.Price - averageOpenPrice
                : averageOpenPrice - execution.Price;
            realized += priceDifference * execution.Quantity * valuePerPoint;
            openQuantity = Math.Max(0m, openQuantity - execution.Quantity);
            if (openQuantity == 0m)
            {
                averageOpenPrice = 0m;
            }
        }

        return realized;
    }
}
