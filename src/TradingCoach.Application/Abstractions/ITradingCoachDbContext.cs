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

    void AddWeeklyReviewAutomationSettings(WeeklyReviewAutomationSettings settings) =>
        throw new NotSupportedException();

    Task<WeeklyReviewAutomationSettings?> FindWeeklyReviewAutomationSettingsAsync(
        Guid userId, bool tracking, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<WeeklyReviewAutomationSettings>> ListEnabledWeeklyReviewAutomationSettingsAsync(
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddWeeklyAutomationRun(WeeklyAutomationRun run) => throw new NotSupportedException();
    void AddScheduledJob(ScheduledJob job) => throw new NotSupportedException();

    Task<bool> TryAddWeeklyAutomationOccurrenceAsync(WeeklyAutomationRun run, ScheduledJob job,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<bool> ScheduledJobExistsAsync(string scheduleKey, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<ScheduledJob?> ClaimNextScheduledJobAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<ScheduledJob?> FindScheduledJobAsync(Guid jobId, bool tracking, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<WeeklyAutomationRun?> FindWeeklyAutomationRunForProcessingAsync(
        Guid runId, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<WeeklyAutomationRun?> FindWeeklyAutomationRunAsync(
        Guid runId, Guid userId, bool tracking, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<WeeklyAutomationRun?> FindWeeklyAutomationRunByAnalysisAsync(
        Guid analysisId, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<(IReadOnlyList<WeeklyAutomationRun> Items, int TotalCount)> ListWeeklyAutomationRunsAsync(
        Guid userId, int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<int> CountAutomaticAiAnalysesAsync(Guid userId, DateTimeOffset from, DateTimeOffset endExclusive,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<(decimal KnownCost, int CostedCount, int CompletedCount)> GetAiCostTotalsAsync(
        Guid userId, DateTimeOffset from, DateTimeOffset endExclusive, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<WeeklyReviewAiAnalysis>> ListWeeklyReviewAiAnalysesForUserAsync(
        Guid userId, DateTimeOffset from, DateTimeOffset endExclusive, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<IReadOnlyList<IctMarketAiAnalysis>> ListIctMarketAiAnalysesForUserAsync(
        Guid userId, DateTimeOffset fromInclusive, DateTimeOffset endExclusive,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddUserNotification(UserNotification notification) => throw new NotSupportedException();
    void AddNotificationDelivery(NotificationDelivery delivery) => throw new NotSupportedException();

    Task<(IReadOnlyList<UserNotification> Items, int TotalCount)> ListUserNotificationsAsync(
        Guid userId, int page, int pageSize, bool? isRead, NotificationType? type,
        DateTimeOffset? from, DateTimeOffset? toInclusive, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<int> CountUnreadNotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<UserNotification?> FindUserNotificationAsync(Guid id, Guid userId, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<IReadOnlyList<UserNotification>> ListUnreadNotificationsAsync(Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<NotificationDelivery?> FindNotificationDeliveryAsync(Guid id, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<string?> FindUserEmailAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<bool> UserNotificationExistsAsync(Guid userId, NotificationType type,
        Guid? automationRunId, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<IReadOnlyList<FuturesProduct>> ListFuturesProductsAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<FuturesProduct?> FindFuturesProductAsync(string rootSymbol, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<FuturesContract>> ListFuturesContractsAsync(Guid futuresProductId,
        DateTimeOffset? expirationFrom, DateTimeOffset? expirationTo, bool activeOnly, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<FuturesContract?> FindFuturesContractBySymbolAsync(string symbol, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<FuturesContract?> FindFuturesContractByProviderInstrumentAsync(string provider,
        long providerInstrumentId, DateTimeOffset at, bool tracking, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    void AddFuturesContract(FuturesContract contract) => throw new NotSupportedException();
    void AddFuturesContractProviderIdentity(FuturesContractProviderIdentity identity) =>
        throw new NotSupportedException();
    void AddFuturesContractRoll(FuturesContractRoll roll) => throw new NotSupportedException();
    Task<IReadOnlyList<FuturesContractRoll>> ListFuturesContractRollsAsync(Guid futuresProductId,
        FuturesRollRule? rule, DateTimeOffset? effectiveFrom, DateTimeOffset? effectiveTo,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddMarketDataIngestionRun(MarketDataIngestionRun run) => throw new NotSupportedException();
    Task<MarketDataIngestionRun?> FindMarketDataIngestionRunAsync(Guid id, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<MarketDataIngestionRun>> ListMarketDataIngestionRunsAsync(int take,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddMarketBar(MarketBar bar) => throw new NotSupportedException();
    Task<bool> TryAddMarketBarAsync(MarketBar bar, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    void AddMarketBarRevision(MarketBarRevision revision) => throw new NotSupportedException();
    Task<MarketBar?> FindMarketBarAsync(Guid futuresContractId, MarketTimeframe timeframe,
        DateTimeOffset openTimeUtc, bool tracking, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<IReadOnlyList<MarketBar>> ListMarketBarsAsync(Guid? futuresProductId, Guid? futuresContractId,
        MarketTimeframe timeframe, DateTimeOffset fromInclusive, DateTimeOffset toExclusive, int take,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<int> CountMarketBarRevisionsAsync(Guid marketBarId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<DateTimeOffset?> GetLatestMarketBarTimeAsync(string rootSymbol,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<int> CountMarketBarsByQualityAsync(MarketDataQualityStatus quality,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddMarketDataGap(MarketDataGap gap) => throw new NotSupportedException();
    Task<bool> MarketDataGapExistsAsync(Guid futuresContractId, MarketTimeframe timeframe,
        DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<MarketDataGap?> FindMarketDataGapAsync(Guid id, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<MarketDataGap>> ListMarketDataGapsAsync(MarketDataGapStatus? status, int take,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<MarketCalendarOverride>> ListMarketCalendarOverridesAsync(string product,
        DateOnly fromInclusive, DateOnly toInclusive, CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddMarketDataJob(MarketDataJob job) => throw new NotSupportedException();
    Task<MarketDataJob?> FindMarketDataJobAsync(Guid id, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<MarketDataJob?> ClaimNextMarketDataJobAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<MarketDataJob>> ListMarketDataJobsAsync(int take,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddIctAnalysisRun(IctAnalysisRun run) => throw new NotSupportedException();
    Task<IctAnalysisRun?> FindIctAnalysisRunAsync(Guid id, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctAnalysisRun?> FindCompletedIctAnalysisRunByHashAsync(string rootSymbol,
        string analysisInputHash, Guid requestedByUserId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<IctAnalysisRun?> ClaimNextIctAnalysisRunAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken) => throw new NotSupportedException();
    void AddIctFeature(IctFeature feature) => throw new NotSupportedException();
    void AddIctFeatureBarReference(IctFeatureBarReference reference) => throw new NotSupportedException();
    void AddIctFeatureSourceReference(IctFeatureSourceReference reference) => throw new NotSupportedException();
    void AddLiquidityPool(LiquidityPool pool) => throw new NotSupportedException();
    void AddIctSessionRange(IctSessionRange range) => throw new NotSupportedException();
    void AddIctScenario(IctScenario scenario) => throw new NotSupportedException();
    void AddIctScenarioFactor(IctScenarioFactor factor) => throw new NotSupportedException();
    void AddIctScenarioObjective(IctScenarioObjective objective) => throw new NotSupportedException();
    void AddIctScenarioFeatureReference(IctScenarioFeatureReference reference) => throw new NotSupportedException();
    void AddIctScenarioOutcome(IctScenarioOutcome outcome) => throw new NotSupportedException();
    void AddIctAnalysisWarning(IctAnalysisWarning warning) => throw new NotSupportedException();
    Task<(IReadOnlyList<IctFeature> Items, int TotalCount)> ListIctFeaturesAsync(Guid analysisId,
        IctFeatureType? featureType, IctDirection? direction, MarketTimeframe? timeframe,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctFeatureState? state, int page, int pageSize,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctFeature?> FindIctFeatureAsync(Guid featureId, bool includeDetails,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<(IReadOnlyList<IctScenario> Items, int TotalCount)> ListIctScenariosAsync(Guid analysisId,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctDirection? direction, IctScenarioState? state,
        int? minimumScore, string? modelCode, string? sessionCode, DayOfWeek? weekday,
        bool? htfAligned, bool? smtPresent, bool? fvgPresent, int page, int pageSize,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<IReadOnlyList<IctScenarioOutcome>> ListIctScenarioOutcomesAsync(Guid analysisId,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctAnalysisRun?> FindLatestIctAnalysisAtAsync(string rootSymbol, DateTimeOffset timestamp,
        Guid requestedByUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctAnalysisRun?> FindActiveIctAnalysisAtAsync(string rootSymbol, DateTimeOffset timestamp,
        Guid requestedByUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctAnalysisRun?> FindIctAnalysisRunForAiAsync(Guid id, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<MarketBar?> FindLatestMarketBarAtAsync(string rootSymbol, DateTimeOffset timestamp,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<int> MarkOverlappingIctAnalysisRunsStaleAsync(DateTimeOffset barOpenTimeUtc,
        DateTimeOffset now, string reason, CancellationToken cancellationToken) => throw new NotSupportedException();

    void AddIctMarketAiAnalysis(IctMarketAiAnalysis analysis, AgentRun run,
        IReadOnlyCollection<IctMarketAiAnalysisIctRun> sources) => throw new NotSupportedException();
    Task<IctMarketAiAnalysis?> FindEquivalentIctMarketAiAnalysisAsync(Guid userId, string analysisKey,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<int> GetNextIctMarketAiGenerationAsync(Guid userId, string analysisKey,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<(IReadOnlyList<IctMarketAiAnalysis> Items, int TotalCount)> ListIctMarketAiAnalysesAsync(
        Guid userId, DateTimeOffset? fromInclusive, DateTimeOffset? toInclusive, IctMarketAiAnalysisStatus? status,
        WeeklyReviewAiOutputLanguage? language, int page, int pageSize,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctMarketAiAnalysis?> FindIctMarketAiAnalysisAsync(Guid id, Guid userId, bool tracking,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IctMarketAiAnalysis?> FindIctMarketAiAnalysisForProcessingAsync(Guid id,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<AgentRun?> ClaimNextIctMarketAgentRunAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<IReadOnlyList<IctMarketAiAnalysis>> ListCurrentIctMarketAiAnalysesAsync(Guid userId,
        DateTimeOffset asOfUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<int> MarkIctMarketAiAnalysesStaleForSourceRunsAsync(IReadOnlyCollection<Guid> sourceRunIds,
        DateTimeOffset now, string reason, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    Task<int> MarkIctMarketAiAnalysesStaleForRecalculationAsync(IctAnalysisRun newRun,
        DateTimeOffset now, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<ITradingCoachTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
