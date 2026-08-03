using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class TradeService(
    ITradingCoachDbContext dbContext,
    IClock clock,
    ICurrentUser currentUser,
    TradeStatisticsCalculator statisticsCalculator,
    IWeeklyReviewStalenessService staleness) : ITradeService
{
    private static readonly string[] JournalAddedFields = ["journalEntry"];
    private static readonly string[] JournalUpdatedFields = ["entryType", "emotion", "confidenceScore", "disciplineScore", "content"];
    private static readonly string[] JournalDeletedFields = ["isDeleted"];
    public async Task<TradeModel> CreateAsync(
        CreateTradeCommand command,
        CancellationToken cancellationToken)
    {
        var account = await dbContext.FindTradingAccountAsync(
            command.TradingAccountId,
            GetRequiredUserId(),
            cancellationToken);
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
        var trade = await dbContext.FindTradeAsync(
            id,
            GetRequiredUserId(),
            includeDetails: true,
            cancellationToken);
        return trade is null ? null : Map(trade);
    }

    public async Task<PagedResult<TradeModel>> ListAsync(
        TradeQuery query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (trades, totalCount) = await dbContext.ListTradesFilteredAsync(
            GetRequiredUserId(),
            query.TradingAccountId,
            query.Instrument,
            query.Status,
            query.TradingSetupId,
            query.Session,
            query.ReviewStatus,
            query.FollowedTradingPlan,
            query.TradingMistakeId,
            query.TagId,
            query.From,
            query.To,
            page,
            pageSize,
            cancellationToken);
        return new(trades.Select(Map).ToArray(), page, pageSize, totalCount);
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
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        trade.TouchUserMetadata(clock.UtcNow);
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
        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, GetRequiredUserId(),
            TradeChangeType.JournalEntryAdded, TradeMutationSupport.Json(JournalAddedFields),
            null, TradeMutationSupport.Json(new { journalEntryId = entry.Id }), null, clock.UtcNow));
        await staleness.MarkAffectedReviewsStaleAsync(trade.Id, trade.TradingAccountId, trade.ClosedAt,
            "Trade journal data used by this review changed.", cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Map(entry);
    }

    public async Task<TradeJournalEntryModel> UpdateJournalEntryAsync(Guid tradeId, Guid journalEntryId,
        UpdateJournalEntryCommand command, CancellationToken cancellationToken)
    {
        var trade = await FindTradeForUpdateAsync(tradeId, cancellationToken);
        TradeMutationSupport.VerifyToken(trade, command.ExpectedConcurrencyToken);
        var entry = trade.JournalEntries.SingleOrDefault(value => value.Id == journalEntryId && !value.IsDeleted)
            ?? throw new EntityNotFoundException(nameof(TradeJournalEntry), journalEntryId);
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        var previous = new { entry.EntryType, entry.Emotion, entry.ConfidenceScore, entry.DisciplineScore, entry.Content };
        entry.Update(command.EntryType, command.Emotion, command.ConfidenceScore,
            command.DisciplineScore, command.Content, clock.UtcNow);
        trade.TouchUserMetadata(clock.UtcNow);
        var current = new { entry.EntryType, entry.Emotion, entry.ConfidenceScore, entry.DisciplineScore, entry.Content };
        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, GetRequiredUserId(),
            TradeChangeType.JournalEntryUpdated, TradeMutationSupport.Json(JournalUpdatedFields),
            TradeMutationSupport.Json(previous), TradeMutationSupport.Json(current), null, clock.UtcNow));
        await staleness.MarkAffectedReviewsStaleAsync(trade.Id, trade.TradingAccountId, trade.ClosedAt,
            "Trade journal data used by this review changed.", cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Map(entry);
    }

    public async Task DeleteJournalEntryAsync(Guid tradeId, Guid journalEntryId,
        string expectedConcurrencyToken, CancellationToken cancellationToken)
    {
        var trade = await FindTradeForUpdateAsync(tradeId, cancellationToken);
        TradeMutationSupport.VerifyToken(trade, expectedConcurrencyToken);
        var entry = trade.JournalEntries.SingleOrDefault(value => value.Id == journalEntryId && !value.IsDeleted)
            ?? throw new EntityNotFoundException(nameof(TradeJournalEntry), journalEntryId);
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        entry.SoftDelete(clock.UtcNow);
        trade.TouchUserMetadata(clock.UtcNow);
        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, GetRequiredUserId(),
            TradeChangeType.JournalEntryDeleted, TradeMutationSupport.Json(JournalDeletedFields),
            TradeMutationSupport.Json(new { isDeleted = false }), TradeMutationSupport.Json(new { isDeleted = true }),
            null, clock.UtcNow));
        await staleness.MarkAffectedReviewsStaleAsync(trade.Id, trade.TradingAccountId, trade.ClosedAt,
            "Trade journal data used by this review changed.", cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Trade> FindTradeForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.FindTradeAsync(id, GetRequiredUserId(), includeDetails: true, cancellationToken)
        ?? throw new EntityNotFoundException(nameof(Trade), id);

    private Guid GetRequiredUserId() => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();

    private TradeModel Map(Trade trade)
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
        var classification = TradeMutationSupport.Map(trade);
        return new(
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
            statistics.AverageEntryPrice,
            statistics.AverageExitPrice,
            statistics.EnteredQuantity,
            statistics.ExitedQuantity,
            statistics.OpenQuantity,
            statistics.ExecutionCount,
            trade.RMultiple,
            trade.Session,
            trade.HigherTimeframeBias,
            trade.FollowedTradingPlan,
            trade.SetupName,
            trade.Notes,
            trade.CreatedAt,
            trade.UpdatedAt,
            trade.Executions.Select(Map).ToArray(),
            trade.JournalEntries.Where(value => !value.IsDeleted).Select(Map).ToArray(),
            trade.ReviewStatus,
            trade.ReviewedAt,
            trade.FrozenAt,
            trade.ClassificationUpdatedAt,
            TradeMutationSupport.Token(trade),
            trade.TradingSetupId,
            trade.ClassificationNotes,
            classification.Tags,
            classification.Mistakes,
            classification.AffectedReviewCount,
            classification.StaleReviewCount);
    }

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
            entry.UpdatedAt,
            entry.IsDeleted,
            entry.DeletedAt);
}
