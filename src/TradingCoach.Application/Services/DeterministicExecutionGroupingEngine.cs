using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class DeterministicExecutionGroupingEngine
{
    public static DeterministicGroupingPlan Group(
        IReadOnlyCollection<GroupingExecutionInput> executions,
        IReadOnlyCollection<GroupingSeed>? seeds = null)
    {
        var plans = new List<MutableTradePlan>();
        var skipped = new List<SkippedGroupingExecution>();
        var seedMap = (seeds ?? [])
            .ToDictionary(seed => seed.GroupingKey, StringComparer.OrdinalIgnoreCase);
        var sequence = 0;

        foreach (var executionGroup in executions
                     .GroupBy(execution => execution.GroupingKey, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            seedMap.TryGetValue(executionGroup.Key, out var seed);
            var signedPosition = seed?.SignedPosition ?? 0m;
            var latestExecutionAt = seed?.LatestExecutionAt;
            MutableTradePlan? active = seed is null
                ? null
                : new MutableTradePlan(
                    ++sequence,
                    seed.TradeId,
                    seed.Instrument,
                    seed.ContractSymbol,
                    seed.Direction,
                    seed.OpenedAt);
            if (active is not null)
            {
                plans.Add(active);
            }

            foreach (var execution in executionGroup
                         .OrderBy(item => item.ExecutedAt)
                         .ThenBy(item => item.SourceRowNumber)
                         .ThenBy(item => item.SourceExecutionKey, StringComparer.Ordinal))
            {
                if (latestExecutionAt is not null && execution.ExecutedAt < latestExecutionAt)
                {
                    skipped.Add(new(
                        execution.ImportedExecutionId,
                        execution.SourceRowNumber,
                        "OUT_OF_ORDER_EXECUTION",
                        "The execution is older than the latest grouped execution for this account and contract. Historical projection rebuilding is not enabled."));
                    continue;
                }

                var signedQuantity = execution.Side == ExecutionSide.Buy
                    ? execution.Quantity
                    : -execution.Quantity;
                if (signedPosition == 0m)
                {
                    active = NewPlan(ref sequence, execution, signedQuantity);
                    plans.Add(active);
                    active.Fragments.Add(Fragment(execution, execution.Quantity, execution.Commission,
                        execution.Fees, ExecutionType.Entry));
                    signedPosition = signedQuantity;
                    latestExecutionAt = execution.ExecutedAt;
                    continue;
                }

                if (Math.Sign(signedPosition) == Math.Sign(signedQuantity))
                {
                    active!.Fragments.Add(Fragment(execution, execution.Quantity, execution.Commission,
                        execution.Fees, ExecutionType.ScaleIn));
                    signedPosition += signedQuantity;
                    latestExecutionAt = execution.ExecutedAt;
                    continue;
                }

                var openQuantity = Math.Abs(signedPosition);
                if (execution.Quantity < openQuantity)
                {
                    active!.Fragments.Add(Fragment(execution, execution.Quantity, execution.Commission,
                        execution.Fees, ExecutionType.ScaleOut));
                    signedPosition += signedQuantity;
                }
                else if (execution.Quantity == openQuantity)
                {
                    active!.Fragments.Add(Fragment(execution, execution.Quantity, execution.Commission,
                        execution.Fees, ExecutionType.Exit));
                    active.ClosedAt = execution.ExecutedAt;
                    signedPosition = 0m;
                    active = null;
                }
                else
                {
                    var closingRatio = openQuantity / execution.Quantity;
                    var closingCommission = execution.Commission * closingRatio;
                    var closingFees = execution.Fees * closingRatio;
                    active!.Fragments.Add(Fragment(execution, openQuantity, closingCommission,
                        closingFees, ExecutionType.Exit));
                    active.ClosedAt = execution.ExecutedAt;

                    var reversalQuantity = execution.Quantity - openQuantity;
                    active = NewPlan(ref sequence, execution, signedQuantity);
                    plans.Add(active);
                    active.Fragments.Add(Fragment(
                        execution,
                        reversalQuantity,
                        execution.Commission - closingCommission,
                        execution.Fees - closingFees,
                        ExecutionType.Entry));
                    signedPosition = Math.Sign(signedQuantity) * reversalQuantity;
                }

                latestExecutionAt = execution.ExecutedAt;
            }
        }

        return new(
            plans
                .Where(plan => plan.Fragments.Count > 0)
                .OrderBy(plan => plan.OpenedAt)
                .ThenBy(plan => plan.Sequence)
                .Select(plan => plan.ToModel())
                .ToArray(),
            skipped
                .OrderBy(item => item.SourceRowNumber)
                .ThenBy(item => item.ImportedExecutionId)
                .ToArray());
    }

    private static MutableTradePlan NewPlan(
        ref int sequence,
        GroupingExecutionInput execution,
        decimal signedQuantity) =>
        new(
            ++sequence,
            null,
            execution.Instrument,
            execution.ContractSymbol,
            signedQuantity > 0 ? TradeDirection.Long : TradeDirection.Short,
            execution.ExecutedAt);

    private static GroupedExecutionFragment Fragment(
        GroupingExecutionInput execution,
        decimal quantity,
        decimal commission,
        decimal fees,
        ExecutionType type) =>
        new(
            execution.ImportedExecutionId,
            execution.SourceRowNumber,
            execution.Side,
            execution.Price,
            quantity,
            execution.ExecutedAt,
            commission,
            fees,
            type,
            execution.SourceExecutionKey);

    private sealed class MutableTradePlan(
        int sequence,
        Guid? existingTradeId,
        string instrument,
        string? contractSymbol,
        TradeDirection direction,
        DateTimeOffset openedAt)
    {
        public int Sequence { get; } = sequence;
        public Guid? ExistingTradeId { get; } = existingTradeId;
        public string Instrument { get; } = instrument;
        public string? ContractSymbol { get; } = contractSymbol;
        public TradeDirection Direction { get; } = direction;
        public DateTimeOffset OpenedAt { get; } = openedAt;
        public DateTimeOffset? ClosedAt { get; set; }
        public List<GroupedExecutionFragment> Fragments { get; } = [];

        public LogicalTradeGroupingPlan ToModel() =>
            new(
                Sequence,
                ExistingTradeId,
                Instrument,
                ContractSymbol,
                Direction,
                OpenedAt,
                ClosedAt,
                Fragments.ToArray());
    }
}
