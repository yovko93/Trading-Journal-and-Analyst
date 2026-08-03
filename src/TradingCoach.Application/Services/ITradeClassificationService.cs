using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public interface ITradeClassificationService
{
    Task<TradeClassificationModel?> GetAsync(Guid tradeId, CancellationToken cancellationToken);
    Task<TradeClassificationModel> UpdateAsync(UpdateTradeClassificationCommand command, CancellationToken cancellationToken);
    Task<TradeClassificationModel> FreezeAsync(FreezeTradeCommand command, CancellationToken cancellationToken);
    Task<TradeClassificationModel> UnfreezeAsync(UnfreezeTradeCommand command, CancellationToken cancellationToken);
    Task<BulkClassificationResult> BulkUpdateAsync(BulkClassificationCommand command, CancellationToken cancellationToken);
}

public interface ITradeCorrectionService
{
    Task<TradeClassificationModel> CorrectAsync(CorrectTradeMetadataCommand command, CancellationToken cancellationToken);
}

public interface IWeeklyReviewStalenessService
{
    Task<int> MarkAffectedReviewsStaleAsync(Guid tradeId, Guid tradingAccountId, DateTimeOffset? closedAt,
        string reason, CancellationToken cancellationToken);
}

public interface ITradeAuditService
{
    Task<IReadOnlyList<TradeAuditEntryModel>> GetHistoryAsync(Guid tradeId, int page, int pageSize,
        CancellationToken cancellationToken);
}

public interface ITradeTaxonomyService
{
    Task<IReadOnlyList<TradeSetupModel>> ListSetupsAsync(bool includeArchived, CancellationToken cancellationToken);
    Task<TradeSetupModel?> GetSetupAsync(Guid id, CancellationToken cancellationToken);
    Task<TradeSetupModel> SaveSetupAsync(SaveTradingSetupCommand command, CancellationToken cancellationToken);
    Task<TradeSetupModel> SetSetupArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken);
    Task<IReadOnlyList<TradeMistakeDefinitionModel>> ListMistakesAsync(bool includeArchived, CancellationToken cancellationToken);
    Task<TradeMistakeDefinitionModel?> GetMistakeAsync(Guid id, CancellationToken cancellationToken);
    Task<TradeMistakeDefinitionModel> SaveMistakeAsync(SaveTradingMistakeCommand command, CancellationToken cancellationToken);
    Task<TradeMistakeDefinitionModel> SetMistakeArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken);
    Task<IReadOnlyList<TradeTagModel>> ListTagsAsync(bool includeArchived, CancellationToken cancellationToken);
    Task<TradeTagModel?> GetTagAsync(Guid id, CancellationToken cancellationToken);
    Task<TradeTagModel> SaveTagAsync(SaveTagCommand command, CancellationToken cancellationToken);
    Task<TradeTagModel> SetTagArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken);
}
