using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public interface ITradeService
{
    Task<TradeModel> CreateAsync(CreateTradeCommand command, CancellationToken cancellationToken);

    Task<TradeModel?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<TradeModel>> ListAsync(TradeQuery query, CancellationToken cancellationToken);

    Task<TradeExecutionModel> AddExecutionAsync(
        Guid tradeId,
        AddTradeExecutionCommand command,
        CancellationToken cancellationToken);

    Task<TradeJournalEntryModel> AddJournalEntryAsync(
        Guid tradeId,
        AddTradeJournalEntryCommand command,
        CancellationToken cancellationToken);

    Task<TradeJournalEntryModel> UpdateJournalEntryAsync(Guid tradeId, Guid journalEntryId,
        UpdateJournalEntryCommand command, CancellationToken cancellationToken);

    Task DeleteJournalEntryAsync(Guid tradeId, Guid journalEntryId, string expectedConcurrencyToken,
        CancellationToken cancellationToken);
}
