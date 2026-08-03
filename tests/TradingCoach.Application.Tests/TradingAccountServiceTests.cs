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
        var userId = Guid.NewGuid();
        var dbContext = new FakeDbContext();
        var service = new TradingAccountService(dbContext, new FakeClock(now), new FakeCurrentUser(userId));
        var command = new CreateTradingAccountCommand(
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
        result.UserId.Should().Be(userId);
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public Guid UserId { get; } = userId;
        public string? Email => "owner@example.test";
    }

    private sealed class FakeDbContext : ITradingCoachDbContext
    {
        public List<TradingAccount> Accounts { get; } = [];

        public List<Trade> Trades { get; } = [];

        public int SaveChangesCalls { get; private set; }

        public void AddTradingAccount(TradingAccount account) => Accounts.Add(account);

        public Task<TradingAccount?> FindTradingAccountAsync(
            Guid id,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.SingleOrDefault(account => account.Id == id && account.UserId == userId));

        public Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TradingAccount>>(
                Accounts.Where(account => account.UserId == userId).ToArray());

        public void AddTrade(Trade trade) => Trades.Add(trade);

        public void AddTradeExecution(TradeExecution execution)
        {
        }

        public void AddTradeJournalEntry(TradeJournalEntry journalEntry)
        {
        }

        public Task<Trade?> FindTradeAsync(
            Guid id,
            Guid userId,
            bool includeDetails,
            CancellationToken cancellationToken) =>
            Task.FromResult(Trades.SingleOrDefault(trade => trade.Id == id));

        public Task<(IReadOnlyList<Trade> Items, int TotalCount)> ListTradesAsync(
            Guid userId,
            Guid? tradingAccountId,
            string? instrument,
            TradeStatus? status,
            int page,
            int pageSize,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<Trade>, int)>((
                Trades.Where(trade => tradingAccountId is null || trade.TradingAccountId == tradingAccountId)
                    .ToArray(),
                Trades.Count));

        public void AddImportBatch(ImportBatch batch)
        {
        }

        public void AddImportedExecution(ImportedExecution execution)
        {
        }

        public void AddImportRowError(ImportRowError rowError)
        {
        }

        public Task<ImportBatch?> FindImportBatchByHashAsync(
            Guid tradingAccountId,
            ImportSource source,
            string fileHash,
            CancellationToken cancellationToken) => Task.FromResult<ImportBatch?>(null);

        public Task<ImportBatch?> FindImportBatchAsync(
            Guid id,
            Guid tradingAccountId,
            Guid userId,
            bool includeRows,
            CancellationToken cancellationToken) => Task.FromResult<ImportBatch?>(null);

        public Task<IReadOnlyList<ImportBatch>> ListImportBatchesAsync(
            Guid tradingAccountId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ImportBatch>>([]);

        public Task<bool> SourceExecutionKeyExistsAsync(
            Guid tradingAccountId,
            string sourceExecutionKey,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<IReadOnlySet<string>> FindExistingSourceExecutionKeysAsync(
            Guid tradingAccountId,
            IReadOnlyCollection<string> sourceExecutionKeys,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());

        public Task<ImportBatch?> FindImportBatchForProcessingAsync(
            Guid importBatchId,
            CancellationToken cancellationToken) => Task.FromResult<ImportBatch?>(null);

        public Task<IReadOnlyList<ImportedExecution>> ListParsedExecutionsAsync(
            Guid importBatchId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ImportedExecution>>([]);

        public Task<IReadOnlyList<Trade>> ListOpenTradesForGroupingAsync(
            Guid tradingAccountId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Trade>>([]);

        public void AddWeeklyReview(WeeklyReview review)
        {
        }

        public void AddWeeklyReviewCalculationChildren(
            IReadOnlyCollection<WeeklyReviewTradeSnapshot> snapshots,
            IReadOnlyCollection<WeeklyReviewBreakdown> breakdowns,
            IReadOnlyCollection<WeeklyReviewEquityPoint> equityPoints,
            IReadOnlyCollection<WeeklyReviewFinding> findings)
        {
        }

        public Task<WeeklyReview?> FindWeeklyReviewByKeyAsync(
            Guid tradingAccountId,
            Guid userId,
            DateOnly weekStartDate,
            string timeZoneId,
            bool tracking,
            CancellationToken cancellationToken) => Task.FromResult<WeeklyReview?>(null);

        public Task<WeeklyReview?> FindWeeklyReviewAsync(
            Guid tradingAccountId,
            Guid userId,
            Guid weeklyReviewId,
            bool includeDetails,
            bool tracking,
            CancellationToken cancellationToken) => Task.FromResult<WeeklyReview?>(null);

        public Task<(IReadOnlyList<WeeklyReview> Items, int TotalCount)> ListWeeklyReviewsAsync(
            Guid tradingAccountId,
            Guid userId,
            DateOnly? fromWeek,
            DateOnly? toWeek,
            WeeklyReviewStatus? status,
            int page,
            int pageSize,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<WeeklyReview>, int)>(([], 0));

        public Task<IReadOnlyList<Trade>> ListEligibleWeeklyReviewTradesAsync(
            Guid tradingAccountId,
            Guid userId,
            DateTimeOffset periodStartUtc,
            DateTimeOffset periodEndUtc,
            CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Trade>>([]);

        public Task DeleteWeeklyReviewCalculationChildrenAsync(
            WeeklyReview review,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<ITradingCoachTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
            Task.FromResult<ITradingCoachTransaction>(new FakeTransaction());

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }

        private sealed class FakeTransaction : ITradingCoachTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
