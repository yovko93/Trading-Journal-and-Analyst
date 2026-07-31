using Microsoft.EntityFrameworkCore;
using TradingCoach.Application.Abstractions;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence;

public sealed class TradingCoachDbContext(DbContextOptions<TradingCoachDbContext> options)
    : DbContext(options), ITradingCoachDbContext
{
    public DbSet<TradingAccount> TradingAccounts => Set<TradingAccount>();

    public DbSet<Trade> Trades => Set<Trade>();

    public DbSet<TradeExecution> TradeExecutions => Set<TradeExecution>();

    public DbSet<TradeJournalEntry> TradeJournalEntries => Set<TradeJournalEntry>();

    public DbSet<TradeScreenshot> TradeScreenshots => Set<TradeScreenshot>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<TradeTag> TradeTags => Set<TradeTag>();

    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();

    public DbSet<WeeklyReview> WeeklyReviews => Set<WeeklyReview>();

    public DbSet<WeeklyReviewFinding> WeeklyReviewFindings => Set<WeeklyReviewFinding>();

    public DbSet<WeeklyReviewTradeReference> WeeklyReviewTradeReferences => Set<WeeklyReviewTradeReference>();

    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    public void AddTradingAccount(TradingAccount account) => TradingAccounts.Add(account);

    public Task<TradingAccount?> FindTradingAccountAsync(Guid id, CancellationToken cancellationToken) =>
        TradingAccounts.SingleOrDefaultAsync(account => account.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var query = TradingAccounts.AsNoTracking();
        if (userId is not null)
        {
            query = query.Where(account => account.UserId == userId);
        }

        return await query.OrderBy(account => account.Name).ToListAsync(cancellationToken);
    }

    public void AddTrade(Trade trade) => Trades.Add(trade);

    public void AddTradeExecution(TradeExecution execution) => TradeExecutions.Add(execution);

    public void AddTradeJournalEntry(TradeJournalEntry journalEntry) =>
        TradeJournalEntries.Add(journalEntry);

    public Task<Trade?> FindTradeAsync(
        Guid id,
        bool includeDetails,
        CancellationToken cancellationToken)
    {
        IQueryable<Trade> query = Trades;
        if (includeDetails)
        {
            query = query
                .Include(trade => trade.Executions)
                .Include(trade => trade.JournalEntries)
                .Include(trade => trade.Screenshots)
                .Include(trade => trade.TradeTags)
                    .ThenInclude(tradeTag => tradeTag.Tag)
                .AsSplitQuery();
        }

        return query.SingleOrDefaultAsync(trade => trade.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Trade>> ListTradesAsync(
        Guid? tradingAccountId,
        CancellationToken cancellationToken)
    {
        var query = Trades
            .AsNoTracking()
            .Include(trade => trade.Executions)
            .Include(trade => trade.JournalEntries)
            .AsSplitQuery();

        if (tradingAccountId is not null)
        {
            query = query.Where(trade => trade.TradingAccountId == tradingAccountId);
        }

        return await query.OrderByDescending(trade => trade.OpenedAt).ToListAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TradingCoachDbContext).Assembly);
    }
}
