using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface ITradingCoachDbContext
{
    void AddTradingAccount(TradingAccount account);

    Task<TradingAccount?> FindTradingAccountAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    void AddTrade(Trade trade);

    void AddTradeExecution(TradeExecution execution);

    void AddTradeJournalEntry(TradeJournalEntry journalEntry);

    Task<Trade?> FindTradeAsync(
        Guid id,
        Guid userId,
        bool includeDetails,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Trade> Items, int TotalCount)> ListTradesAsync(
        Guid userId,
        Guid? tradingAccountId,
        string? instrument,
        TradeStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    void AddImportBatch(ImportBatch batch);

    void AddImportedExecution(ImportedExecution execution);

    void AddImportRowError(ImportRowError rowError);

    Task<ImportBatch?> FindImportBatchByHashAsync(
        Guid tradingAccountId,
        ImportSource source,
        string fileHash,
        CancellationToken cancellationToken);

    Task<ImportBatch?> FindImportBatchAsync(
        Guid id,
        Guid tradingAccountId,
        Guid userId,
        bool includeRows,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportBatch>> ListImportBatchesAsync(
        Guid tradingAccountId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<bool> SourceExecutionKeyExistsAsync(
        Guid tradingAccountId,
        string sourceExecutionKey,
        CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> FindExistingSourceExecutionKeysAsync(
        Guid tradingAccountId,
        IReadOnlyCollection<string> sourceExecutionKeys,
        CancellationToken cancellationToken);

    Task<ImportBatch?> FindImportBatchForProcessingAsync(
        Guid importBatchId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportedExecution>> ListParsedExecutionsAsync(
        Guid importBatchId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Trade>> ListOpenTradesForGroupingAsync(
        Guid tradingAccountId,
        CancellationToken cancellationToken);

    void AddWeeklyReview(WeeklyReview review);

    void AddWeeklyReviewCalculationChildren(
        IReadOnlyCollection<WeeklyReviewTradeSnapshot> snapshots,
        IReadOnlyCollection<WeeklyReviewBreakdown> breakdowns,
        IReadOnlyCollection<WeeklyReviewEquityPoint> equityPoints,
        IReadOnlyCollection<WeeklyReviewFinding> findings);

    Task<WeeklyReview?> FindWeeklyReviewByKeyAsync(
        Guid tradingAccountId,
        Guid userId,
        DateOnly weekStartDate,
        string timeZoneId,
        bool tracking,
        CancellationToken cancellationToken);

    Task<WeeklyReview?> FindWeeklyReviewAsync(
        Guid tradingAccountId,
        Guid userId,
        Guid weeklyReviewId,
        bool includeDetails,
        bool tracking,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<WeeklyReview> Items, int TotalCount)> ListWeeklyReviewsAsync(
        Guid tradingAccountId,
        Guid userId,
        DateOnly? fromWeek,
        DateOnly? toWeek,
        WeeklyReviewStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Trade>> ListEligibleWeeklyReviewTradesAsync(
        Guid tradingAccountId,
        Guid userId,
        DateTimeOffset periodStartUtc,
        DateTimeOffset periodEndUtc,
        CancellationToken cancellationToken);

    Task DeleteWeeklyReviewCalculationChildrenAsync(
        WeeklyReview review,
        CancellationToken cancellationToken);

    Task<ITradingCoachTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
