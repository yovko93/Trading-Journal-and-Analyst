using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class TradingAccountServiceTests
{
    [Fact]
    public async Task CreateAsyncPersistsAndReturnsTradingAccount()
    {
        var now = new DateTimeOffset(2026, 7, 31, 9, 30, 0, TimeSpan.Zero);
        var dbContext = new FakeDbContext();
        var service = new TradingAccountService(dbContext, new FakeClock(now));
        var command = new CreateTradingAccountCommand(
            Guid.NewGuid(),
            "Primary",
            "Tradovate",
            null,
            AccountType.Personal,
            25_000m,
            null,
            true);

        var result = await service.CreateAsync(command, CancellationToken.None);

        result.Name.Should().Be("Primary");
        result.Currency.Should().Be("USD");
        result.CreatedAt.Should().Be(now);
        dbContext.Accounts.Should().ContainSingle(account => account.Id == result.Id);
        dbContext.SaveChangesCalls.Should().Be(1);
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class FakeDbContext : ITradingCoachDbContext
    {
        public List<TradingAccount> Accounts { get; } = [];

        public List<Trade> Trades { get; } = [];

        public int SaveChangesCalls { get; private set; }

        public void AddTradingAccount(TradingAccount account) => Accounts.Add(account);

        public Task<TradingAccount?> FindTradingAccountAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.SingleOrDefault(account => account.Id == id));

        public Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
            Guid? userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TradingAccount>>(
                Accounts.Where(account => userId is null || account.UserId == userId).ToArray());

        public void AddTrade(Trade trade) => Trades.Add(trade);

        public void AddTradeExecution(TradeExecution execution)
        {
        }

        public void AddTradeJournalEntry(TradeJournalEntry journalEntry)
        {
        }

        public Task<Trade?> FindTradeAsync(
            Guid id,
            bool includeDetails,
            CancellationToken cancellationToken) =>
            Task.FromResult(Trades.SingleOrDefault(trade => trade.Id == id));

        public Task<IReadOnlyList<Trade>> ListTradesAsync(
            Guid? tradingAccountId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Trade>>(
                Trades.Where(trade => tradingAccountId is null || trade.TradingAccountId == tradingAccountId)
                    .ToArray());

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }
    }
}
