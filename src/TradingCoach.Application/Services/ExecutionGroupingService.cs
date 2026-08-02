using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class ExecutionGroupingService(
    ITradingCoachDbContext dbContext,
    IClock clock,
    TradeStatisticsCalculator statisticsCalculator,
    IFuturesContractSpecificationProvider specifications) : IExecutionGroupingService
{
    public async Task<ExecutionGroupingResult> GroupAsync(
        Guid importBatchId,
        CancellationToken cancellationToken)
    {
        var batch = await dbContext.FindImportBatchForProcessingAsync(importBatchId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(ImportBatch), importBatchId);
        var imported = await dbContext.ListParsedExecutionsAsync(importBatchId, cancellationToken);
        if (imported.Count == 0)
        {
            return new(0, 0, 0, [], []);
        }

        var openTrades = await dbContext.ListOpenTradesForGroupingAsync(
            batch.TradingAccountId,
            cancellationToken);
        var seeds = openTrades
            .Where(trade => trade.Executions.Count > 0)
            .GroupBy(trade => trade.ContractSymbol ?? trade.Instrument, StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(trade => trade.Executions.Max(execution => execution.ExecutedAt))
                .First())
            .Select(CreateSeed)
            .Where(seed => seed.SignedPosition != 0m)
            .ToArray();
        var plan = DeterministicExecutionGroupingEngine.Group(imported.Select(Map).ToArray(), seeds);
        var importedById = imported.ToDictionary(execution => execution.Id);
        var existingTradesById = openTrades.ToDictionary(trade => trade.Id);
        var touchedTrades = new Dictionary<Guid, Trade>();
        var generatedBySource = new Dictionary<Guid, List<TradeExecution>>();
        var createdTrades = 0;
        var createdExecutions = 0;

        foreach (var tradePlan in plan.Trades)
        {
            Trade trade;
            if (tradePlan.ExistingTradeId is { } existingTradeId)
            {
                trade = existingTradesById[existingTradeId];
            }
            else
            {
                trade = new Trade(
                    batch.TradingAccountId,
                    tradePlan.Instrument,
                    tradePlan.ContractSymbol,
                    tradePlan.Direction,
                    tradePlan.OpenedAt,
                    null,
                    null,
                    null,
                    TradingSession.Unknown,
                    MarketBias.Unknown,
                    false,
                    null,
                    null,
                    clock.UtcNow);
                dbContext.AddTrade(trade);
                createdTrades++;
            }

            touchedTrades[trade.Id] = trade;
            foreach (var fragment in tradePlan.Fragments)
            {
                var source = importedById[fragment.ImportedExecutionId];
                var generated = new TradeExecution(
                    trade.Id,
                    source.ExternalExecutionId,
                    fragment.Side,
                    fragment.Price,
                    fragment.Quantity,
                    fragment.ExecutedAt,
                    fragment.Commission,
                    fragment.Fees,
                    fragment.ExecutionType,
                    clock.UtcNow,
                    source.Id);
                trade.AddExecution(generated, clock.UtcNow);
                dbContext.AddTradeExecution(generated);
                if (!generatedBySource.TryGetValue(source.Id, out var generatedForSource))
                {
                    generatedForSource = [];
                    generatedBySource[source.Id] = generatedForSource;
                }

                generatedForSource.Add(generated);
                createdExecutions++;
            }

            ApplyStatistics(trade, tradePlan.ClosedAt);
        }

        foreach (var sourceExecutions in generatedBySource)
        {
            var source = importedById[sourceExecutions.Key];
            var primary = sourceExecutions.Value[0];
            source.MarkGrouped(primary.TradeId, primary.Id, clock.UtcNow);
        }

        foreach (var skipped in plan.SkippedExecutions)
        {
            importedById[skipped.ImportedExecutionId].MarkSkipped(
                skipped.ErrorCode,
                skipped.ErrorMessage,
                clock.UtcNow);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var warnings = touchedTrades.Values
            .Where(trade => specifications.GetSpecification(trade.Instrument) is null)
            .Select(trade =>
                $"No futures point value is configured for {trade.Instrument}; gross and net P&L are unavailable.")
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var errors = plan.SkippedExecutions
            .Select(skipped => new ImportErrorModel(
                skipped.SourceRowNumber,
                skipped.ErrorCode,
                skipped.ErrorMessage))
            .ToArray();
        return new(createdTrades, createdExecutions, errors.Length, warnings, errors);
    }

    private void ApplyStatistics(Trade trade, DateTimeOffset? closedAt)
    {
        var statistics = statisticsCalculator.Calculate(
            trade.Instrument,
            trade.Direction,
            trade.Executions.Select(execution => new TradeCalculationExecution(
                execution.Side,
                execution.ExecutionType,
                execution.Price,
                execution.Quantity,
                execution.Commission,
                execution.Fees,
                execution.ExecutedAt)).ToArray());

        if (closedAt is not null)
        {
            trade.Close(
                closedAt.Value,
                statistics.GrossProfitLoss,
                statistics.NetProfitLoss,
                statistics.TotalCommission,
                statistics.TotalFees,
                null,
                clock.UtcNow);
        }
        else
        {
            trade.UpdateCalculatedValues(
                statistics.GrossProfitLoss,
                statistics.NetProfitLoss,
                statistics.TotalCommission,
                statistics.TotalFees,
                clock.UtcNow);
        }
    }

    private static GroupingSeed CreateSeed(Trade trade)
    {
        var signedPosition = trade.Executions.Sum(execution =>
            execution.Side == ExecutionSide.Buy ? execution.Quantity : -execution.Quantity);
        return new(
            trade.Id,
            trade.Instrument,
            trade.ContractSymbol,
            trade.Direction,
            signedPosition,
            trade.OpenedAt,
            trade.Executions.Max(execution => execution.ExecutedAt));
    }

    private static GroupingExecutionInput Map(ImportedExecution execution) =>
        new(
            execution.Id,
            execution.SourceRowNumber,
            execution.Instrument,
            execution.ContractSymbol,
            execution.Side,
            execution.Price,
            execution.Quantity,
            execution.ExecutedAt,
            execution.Commission,
            execution.Fees,
            execution.SourceExecutionKey);
}
