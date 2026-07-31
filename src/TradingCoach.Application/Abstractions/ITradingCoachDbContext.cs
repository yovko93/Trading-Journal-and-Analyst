using TradingCoach.Domain.Entities;

namespace TradingCoach.Application.Abstractions;

public interface ITradingCoachDbContext
{
    void AddTradingAccount(TradingAccount account);

    Task<TradingAccount?> FindTradingAccountAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
        Guid? userId,
        CancellationToken cancellationToken);

    void AddTrade(Trade trade);

    void AddTradeExecution(TradeExecution execution);

    void AddTradeJournalEntry(TradeJournalEntry journalEntry);

    Task<Trade?> FindTradeAsync(Guid id, bool includeDetails, CancellationToken cancellationToken);

    Task<IReadOnlyList<Trade>> ListTradesAsync(
        Guid? tradingAccountId,
        CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
