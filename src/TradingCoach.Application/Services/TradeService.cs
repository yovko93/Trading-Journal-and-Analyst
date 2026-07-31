using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Application.Services;

internal sealed class TradeService(
    ITradingCoachDbContext dbContext,
    IClock clock) : ITradeService
{
    public async Task<TradeModel> CreateAsync(
        CreateTradeCommand command,
        CancellationToken cancellationToken)
    {
        var account = await dbContext.FindTradingAccountAsync(command.TradingAccountId, cancellationToken);
        if (account is null)
        {
            throw new EntityNotFoundException(nameof(TradingAccount), command.TradingAccountId);
        }

        var trade = new Trade(
            command.TradingAccountId,
            command.Instrument,
            command.ContractSymbol,
            command.Direction,
            command.OpenedAt,
            command.InitialStopPrice,
            command.PlannedTargetPrice,
            command.PlannedRiskAmount,
            command.Session,
            command.HigherTimeframeBias,
            command.FollowedTradingPlan,
            command.SetupName,
            command.Notes,
            clock.UtcNow);

        dbContext.AddTrade(trade);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(trade);
    }

    public async Task<TradeModel?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var trade = await dbContext.FindTradeAsync(id, includeDetails: true, cancellationToken);
        return trade is null ? null : Map(trade);
    }

    public async Task<IReadOnlyList<TradeModel>> ListAsync(
        Guid? tradingAccountId,
        CancellationToken cancellationToken)
    {
        var trades = await dbContext.ListTradesAsync(tradingAccountId, cancellationToken);
        return trades.Select(Map).ToArray();
    }

    public async Task<TradeExecutionModel> AddExecutionAsync(
        Guid tradeId,
        AddTradeExecutionCommand command,
        CancellationToken cancellationToken)
    {
        var trade = await FindTradeForUpdateAsync(tradeId, cancellationToken);
        var execution = new TradeExecution(
            tradeId,
            command.ExternalExecutionId,
            command.Side,
            command.Price,
            command.Quantity,
            command.ExecutedAt,
            command.Commission,
            command.Fees,
            command.ExecutionType,
            clock.UtcNow);

        trade.AddExecution(execution, clock.UtcNow);
        dbContext.AddTradeExecution(execution);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(execution);
    }

    public async Task<TradeJournalEntryModel> AddJournalEntryAsync(
        Guid tradeId,
        AddTradeJournalEntryCommand command,
        CancellationToken cancellationToken)
    {
        var trade = await FindTradeForUpdateAsync(tradeId, cancellationToken);
        var entry = new TradeJournalEntry(
            tradeId,
            command.EntryType,
            command.Emotion,
            command.ConfidenceScore,
            command.DisciplineScore,
            command.Content,
            clock.UtcNow);

        trade.AddJournalEntry(entry, clock.UtcNow);
        dbContext.AddTradeJournalEntry(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(entry);
    }

    private async Task<Trade> FindTradeForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.FindTradeAsync(id, includeDetails: true, cancellationToken)
        ?? throw new EntityNotFoundException(nameof(Trade), id);

    private static TradeModel Map(Trade trade) =>
        new(
            trade.Id,
            trade.TradingAccountId,
            trade.Instrument,
            trade.ContractSymbol,
            trade.Direction,
            trade.Status,
            trade.OpenedAt,
            trade.ClosedAt,
            trade.InitialStopPrice,
            trade.PlannedTargetPrice,
            trade.PlannedRiskAmount,
            trade.GrossProfitLoss,
            trade.NetProfitLoss,
            trade.Commission,
            trade.Fees,
            trade.RMultiple,
            trade.Session,
            trade.HigherTimeframeBias,
            trade.FollowedTradingPlan,
            trade.SetupName,
            trade.Notes,
            trade.CreatedAt,
            trade.UpdatedAt,
            trade.Executions.Select(Map).ToArray(),
            trade.JournalEntries.Select(Map).ToArray());

    private static TradeExecutionModel Map(TradeExecution execution) =>
        new(
            execution.Id,
            execution.ExternalExecutionId,
            execution.Side,
            execution.Price,
            execution.Quantity,
            execution.ExecutedAt,
            execution.Commission,
            execution.Fees,
            execution.ExecutionType,
            execution.CreatedAt);

    private static TradeJournalEntryModel Map(TradeJournalEntry entry) =>
        new(
            entry.Id,
            entry.EntryType,
            entry.Emotion,
            entry.ConfidenceScore,
            entry.DisciplineScore,
            entry.Content,
            entry.CreatedAt,
            entry.UpdatedAt);
}
