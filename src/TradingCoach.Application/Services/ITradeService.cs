using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public interface ITradeService
{
    Task<TradeModel> CreateAsync(CreateTradeCommand command, CancellationToken cancellationToken);

    Task<TradeModel?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradeModel>> ListAsync(
        Guid? tradingAccountId,
        CancellationToken cancellationToken);

    Task<TradeExecutionModel> AddExecutionAsync(
        Guid tradeId,
        AddTradeExecutionCommand command,
        CancellationToken cancellationToken);

    Task<TradeJournalEntryModel> AddJournalEntryAsync(
        Guid tradeId,
        AddTradeJournalEntryCommand command,
        CancellationToken cancellationToken);
}
