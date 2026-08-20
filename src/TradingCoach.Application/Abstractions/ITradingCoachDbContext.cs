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

    void AddTradingSetup(TradingSetup setup) => throw new NotSupportedException();

    Task<TradingSetup?> FindTradingSetupAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<TradingSetup>> ListTradingSetupsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    void AddTradingMistake(TradingMistake mistake) => throw new NotSupportedException();

    Task<TradingMistake?> FindTradingMistakeAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<TradingMistake>> ListTradingMistakesAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    void AddTag(Tag tag) => throw new NotSupportedException();

    Task<Tag?> FindTagAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<Tag>> ListTagsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    void AddTradeAudit(TradeChangeAudit audit) => throw new NotSupportedException();

    Task<IReadOnlyList<TradeChangeAudit>> ListTradeAuditsAsync(Guid tradeId, Guid userId, int skip, int take, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<WeeklyReview>> ListCalculatedReviewsContainingTradeAsync(Guid tradeId, Guid tradingAccountId, DateTimeOffset closedAt, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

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

    Task<(IReadOnlyList<Trade> Items, int TotalCount)> ListTradesFilteredAsync(
        Guid userId, Guid? tradingAccountId, string? instrument, TradeStatus? status,
        Guid? tradingSetupId, TradingSession? session, TradeReviewStatus? reviewStatus,
        bool? followedTradingPlan, Guid? tradingMistakeId, Guid? tagId,
        DateTimeOffset? openedFrom, DateTimeOffset? openedTo, int page, int pageSize,
        CancellationToken cancellationToken) =>
        ListTradesAsync(userId, tradingAccountId, instrument, status, page, pageSize, cancellationToken);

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

    void AddWeeklyReviewAiAnalysis(WeeklyReviewAiAnalysis analysis, AgentRun run) =>
        throw new NotSupportedException();

    void AddWeeklyReviewAiFindings(IReadOnlyCollection<WeeklyReviewFinding> findings) =>
        throw new NotSupportedException();

    Task<WeeklyReviewAiAnalysis?> FindEquivalentWeeklyReviewAiAnalysisAsync(
        Guid weeklyReviewId, string analysisKey, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<int> GetNextWeeklyReviewAiGenerationAsync(
        Guid weeklyReviewId, string analysisKey, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<(IReadOnlyList<WeeklyReviewAiAnalysis> Items, int TotalCount)> ListWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, Guid userId, int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<WeeklyReviewAiAnalysis?> FindWeeklyReviewAiAnalysisAsync(
        Guid tradingAccountId, Guid weeklyReviewId, Guid analysisId, Guid userId, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<WeeklyReviewAiAnalysis?> FindWeeklyReviewAiAnalysisForProcessingAsync(
        Guid analysisId, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<AgentRun?> FindAgentRunAsync(Guid runId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<AgentRun?> ClaimNextWeeklyReviewAgentRunAsync(
        string leaseOwner, DateTimeOffset now, TimeSpan leaseDuration, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<WeeklyReviewAiAnalysis>> ListCurrentWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task SupersedeWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, DateTimeOffset supersededAt, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<ITradingCoachTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
