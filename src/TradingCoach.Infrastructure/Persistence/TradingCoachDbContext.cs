using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Application.Abstractions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.Identity;

namespace TradingCoach.Infrastructure.Persistence;

public sealed class TradingCoachDbContext(DbContextOptions<TradingCoachDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), ITradingCoachDbContext
{
    public DbSet<TradingAccount> TradingAccounts => Set<TradingAccount>();

    public DbSet<Trade> Trades => Set<Trade>();

    public DbSet<TradeExecution> TradeExecutions => Set<TradeExecution>();

    public DbSet<TradeJournalEntry> TradeJournalEntries => Set<TradeJournalEntry>();

    public DbSet<TradeScreenshot> TradeScreenshots => Set<TradeScreenshot>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<TradeTag> TradeTags => Set<TradeTag>();

    public DbSet<TradingSetup> TradingSetups => Set<TradingSetup>();

    public DbSet<TradingMistake> TradingMistakes => Set<TradingMistake>();

    public DbSet<TradeMistake> TradeMistakes => Set<TradeMistake>();

    public DbSet<TradeChangeAudit> TradeChangeAudits => Set<TradeChangeAudit>();

    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();

    public DbSet<ImportedExecution> ImportedExecutions => Set<ImportedExecution>();

    public DbSet<ImportRowError> ImportRowErrors => Set<ImportRowError>();

    public DbSet<WeeklyReview> WeeklyReviews => Set<WeeklyReview>();

    public DbSet<WeeklyReviewFinding> WeeklyReviewFindings => Set<WeeklyReviewFinding>();

    public DbSet<WeeklyReviewTradeReference> WeeklyReviewTradeReferences => Set<WeeklyReviewTradeReference>();

    public DbSet<WeeklyReviewTradeSnapshot> WeeklyReviewTradeSnapshots => Set<WeeklyReviewTradeSnapshot>();

    public DbSet<WeeklyReviewBreakdown> WeeklyReviewBreakdowns => Set<WeeklyReviewBreakdown>();

    public DbSet<WeeklyReviewEquityPoint> WeeklyReviewEquityPoints => Set<WeeklyReviewEquityPoint>();

    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    public DbSet<WeeklyReviewAiAnalysis> WeeklyReviewAiAnalyses => Set<WeeklyReviewAiAnalysis>();

    public DbSet<WeeklyReviewAutomationSettings> WeeklyReviewAutomationSettings => Set<WeeklyReviewAutomationSettings>();
    public DbSet<WeeklyReviewAutomationAccount> WeeklyReviewAutomationAccounts => Set<WeeklyReviewAutomationAccount>();
    public DbSet<WeeklyAutomationRun> WeeklyAutomationRuns => Set<WeeklyAutomationRun>();
    public DbSet<ScheduledJob> ScheduledJobs => Set<ScheduledJob>();
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<FuturesProduct> FuturesProducts => Set<FuturesProduct>();
    public DbSet<FuturesContract> FuturesContracts => Set<FuturesContract>();
    public DbSet<FuturesContractProviderIdentity> FuturesContractProviderIdentities => Set<FuturesContractProviderIdentity>();
    public DbSet<FuturesContractRoll> FuturesContractRolls => Set<FuturesContractRoll>();
    public DbSet<MarketBar> MarketBars => Set<MarketBar>();
    public DbSet<MarketBarRevision> MarketBarRevisions => Set<MarketBarRevision>();
    public DbSet<MarketDataIngestionRun> MarketDataIngestionRuns => Set<MarketDataIngestionRun>();
    public DbSet<MarketDataGap> MarketDataGaps => Set<MarketDataGap>();
    public DbSet<MarketCalendarOverride> MarketCalendarOverrides => Set<MarketCalendarOverride>();
    public DbSet<MarketDataJob> MarketDataJobs => Set<MarketDataJob>();
    public DbSet<IctAnalysisRun> IctAnalysisRuns => Set<IctAnalysisRun>();
    public DbSet<IctFeature> IctFeatures => Set<IctFeature>();
    public DbSet<IctFeatureBarReference> IctFeatureBarReferences => Set<IctFeatureBarReference>();
    public DbSet<IctFeatureSourceReference> IctFeatureSourceReferences => Set<IctFeatureSourceReference>();
    public DbSet<LiquidityPool> IctLiquidityPools => Set<LiquidityPool>();
    public DbSet<IctSessionRange> IctSessionRanges => Set<IctSessionRange>();
    public DbSet<IctScenario> IctScenarios => Set<IctScenario>();
    public DbSet<IctScenarioFactor> IctScenarioFactors => Set<IctScenarioFactor>();
    public DbSet<IctScenarioObjective> IctScenarioObjectives => Set<IctScenarioObjective>();
    public DbSet<IctScenarioFeatureReference> IctScenarioFeatureReferences => Set<IctScenarioFeatureReference>();
    public DbSet<IctScenarioOutcome> IctScenarioOutcomes => Set<IctScenarioOutcome>();
    public DbSet<IctAnalysisWarning> IctAnalysisWarnings => Set<IctAnalysisWarning>();
    public DbSet<IctMarketAiAnalysis> IctMarketAiAnalyses => Set<IctMarketAiAnalysis>();
    public DbSet<IctMarketAiAnalysisIctRun> IctMarketAiAnalysisIctRuns => Set<IctMarketAiAnalysisIctRun>();
    public DbSet<LiveMarketDataCursor> LiveMarketDataCursors => Set<LiveMarketDataCursor>();
    public DbSet<LiveMarketDataSession> LiveMarketDataSessions => Set<LiveMarketDataSession>();
    public DbSet<LiveMarketDataLease> LiveMarketDataLeases => Set<LiveMarketDataLease>();
    public DbSet<LiveMarketDataDiagnosticSnapshot> LiveMarketDataDiagnosticSnapshots => Set<LiveMarketDataDiagnosticSnapshot>();

    public void AddTradingAccount(TradingAccount account) => TradingAccounts.Add(account);

    public Task<TradingAccount?> FindTradingAccountAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken) =>
        TradingAccounts.SingleOrDefaultAsync(
            account => account.Id == id && account.UserId == userId,
            cancellationToken);

    public async Task<IReadOnlyList<TradingAccount>> ListTradingAccountsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await TradingAccounts
            .AsNoTracking()
            .Where(account => account.UserId == userId)
            .OrderBy(account => account.Name)
            .ToListAsync(cancellationToken);
    }

    public void AddTrade(Trade trade) => Trades.Add(trade);

    public void AddTradeExecution(TradeExecution execution) => TradeExecutions.Add(execution);

    public void AddTradeJournalEntry(TradeJournalEntry journalEntry) =>
        TradeJournalEntries.Add(journalEntry);

    public void AddTradingSetup(TradingSetup setup) => TradingSetups.Add(setup);

    public Task<TradingSetup?> FindTradingSetupAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        TradingSetups.Include(value => value.Trades)
            .SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<TradingSetup>> ListTradingSetupsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken)
    {
        var query = TradingSetups.Include(value => value.Trades).Where(value => value.UserId == userId);
        if (!includeArchived) query = query.Where(value => !value.IsArchived && value.IsActive);
        return await query.OrderBy(value => value.Name).ToListAsync(cancellationToken);
    }

    public void AddTradingMistake(TradingMistake mistake) => TradingMistakes.Add(mistake);

    public Task<TradingMistake?> FindTradingMistakeAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        TradingMistakes.Include(value => value.TradeMistakes)
            .SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<TradingMistake>> ListTradingMistakesAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken)
    {
        var query = TradingMistakes.Include(value => value.TradeMistakes).Where(value => value.UserId == userId);
        if (!includeArchived) query = query.Where(value => !value.IsArchived && value.IsActive);
        return await query.OrderBy(value => value.Name).ToListAsync(cancellationToken);
    }

    public void AddTag(Tag tag) => Tags.Add(tag);

    public Task<Tag?> FindTagAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        Tags.Include(value => value.TradeTags)
            .SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Tag>> ListTagsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken)
    {
        var query = Tags.Include(value => value.TradeTags).Where(value => value.UserId == userId);
        if (!includeArchived) query = query.Where(value => !value.IsArchived && value.IsActive);
        return await query.OrderBy(value => value.Name).ToListAsync(cancellationToken);
    }

    public void AddTradeAudit(TradeChangeAudit audit) => TradeChangeAudits.Add(audit);

    public async Task<IReadOnlyList<TradeChangeAudit>> ListTradeAuditsAsync(
        Guid tradeId, Guid userId, int skip, int take, CancellationToken cancellationToken) =>
        await TradeChangeAudits.AsNoTracking()
            .Where(value => value.TradeId == tradeId && value.UserId == userId)
            .OrderByDescending(value => value.CreatedAt).ThenByDescending(value => value.Id)
            .Skip(skip).Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WeeklyReview>> ListCalculatedReviewsContainingTradeAsync(
        Guid tradeId, Guid tradingAccountId, DateTimeOffset closedAt, CancellationToken cancellationToken) =>
        await WeeklyReviews
            .Where(value => value.TradingAccountId == tradingAccountId
                && value.PeriodStartUtc <= closedAt
                && value.PeriodEndUtc > closedAt
                && value.TradeSnapshots.Any(snapshot => snapshot.TradeId == tradeId)
                && (value.Status == WeeklyReviewStatus.StatisticsCompleted
                    || value.Status == WeeklyReviewStatus.AwaitingAiAnalysis
                    || value.Status == WeeklyReviewStatus.Completed))
            .OrderBy(value => value.PeriodStartUtc).ThenBy(value => value.Id)
            .ToListAsync(cancellationToken);

    public Task<Trade?> FindTradeAsync(
        Guid id,
        Guid userId,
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
                .Include(trade => trade.TradeMistakes)
                    .ThenInclude(tradeMistake => tradeMistake.TradingMistake)
                .Include(trade => trade.TradingSetup)
                .Include(trade => trade.WeeklyReviewSnapshots)
                    .ThenInclude(snapshot => snapshot.WeeklyReview)
                .AsSplitQuery();
        }

        return query.SingleOrDefaultAsync(
            trade => trade.Id == id && trade.TradingAccount!.UserId == userId,
            cancellationToken);
    }

    public async Task<(IReadOnlyList<Trade> Items, int TotalCount)> ListTradesAsync(
        Guid userId,
        Guid? tradingAccountId,
        string? instrument,
        TradeStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
        => await ListTradesFilteredAsync(userId, tradingAccountId, instrument, status, null, null,
            null, null, null, null, null, null, page, pageSize, cancellationToken);

    public async Task<(IReadOnlyList<Trade> Items, int TotalCount)> ListTradesFilteredAsync(
        Guid userId, Guid? tradingAccountId, string? instrument, TradeStatus? status,
        Guid? tradingSetupId, TradingSession? session, TradeReviewStatus? reviewStatus,
        bool? followedTradingPlan, Guid? tradingMistakeId, Guid? tagId,
        DateTimeOffset? openedFrom, DateTimeOffset? openedTo, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var query = Trades
            .AsNoTracking()
            .Where(trade => trade.TradingAccount!.UserId == userId)
            .Include(trade => trade.Executions)
            .Include(trade => trade.JournalEntries)
            .Include(trade => trade.TradeTags).ThenInclude(value => value.Tag)
            .Include(trade => trade.TradeMistakes).ThenInclude(value => value.TradingMistake)
            .Include(trade => trade.TradingSetup)
            .Include(trade => trade.WeeklyReviewSnapshots).ThenInclude(value => value.WeeklyReview)
            .AsSplitQuery();

        if (tradingAccountId is not null)
        {
            query = query.Where(trade => trade.TradingAccountId == tradingAccountId);
        }

        if (!string.IsNullOrWhiteSpace(instrument))
        {
            var normalizedInstrument = instrument.Trim().ToUpperInvariant();
            query = query.Where(trade => trade.Instrument == normalizedInstrument);
        }

        if (status is not null)
        {
            query = query.Where(trade => trade.Status == status);
        }

        if (tradingSetupId is not null) query = query.Where(trade => trade.TradingSetupId == tradingSetupId);
        if (session is not null) query = query.Where(trade => trade.Session == session);
        if (reviewStatus is not null) query = query.Where(trade => trade.ReviewStatus == reviewStatus);
        if (followedTradingPlan is not null) query = query.Where(trade => trade.FollowedTradingPlan == followedTradingPlan);
        if (tradingMistakeId is not null) query = query.Where(trade => trade.TradeMistakes.Any(value => value.TradingMistakeId == tradingMistakeId));
        if (tagId is not null) query = query.Where(trade => trade.TradeTags.Any(value => value.TagId == tagId));
        if (openedFrom is not null) query = query.Where(trade => trade.OpenedAt >= openedFrom);
        if (openedTo is not null) query = query.Where(trade => trade.OpenedAt < openedTo);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(trade => trade.OpenedAt)
            .ThenBy(trade => trade.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public void AddImportBatch(ImportBatch batch) => ImportBatches.Add(batch);

    public void AddImportedExecution(ImportedExecution execution) => ImportedExecutions.Add(execution);

    public void AddImportRowError(ImportRowError rowError) => ImportRowErrors.Add(rowError);

    public Task<ImportBatch?> FindImportBatchByHashAsync(
        Guid tradingAccountId,
        ImportSource source,
        string fileHash,
        CancellationToken cancellationToken) =>
        ImportBatches.AsNoTracking().SingleOrDefaultAsync(
            batch => batch.TradingAccountId == tradingAccountId
                && batch.Source == source
                && batch.FileHash == fileHash
                && batch.Status != ImportStatus.Failed,
            cancellationToken);

    public Task<ImportBatch?> FindImportBatchAsync(
        Guid id,
        Guid tradingAccountId,
        Guid userId,
        bool includeRows,
        CancellationToken cancellationToken)
    {
        IQueryable<ImportBatch> query = ImportBatches.AsNoTracking();
        if (includeRows)
        {
            query = query
                .Include(batch => batch.ImportedExecutions)
                .Include(batch => batch.RowErrors)
                .AsSplitQuery();
        }

        return query.SingleOrDefaultAsync(
            batch => batch.Id == id
                && batch.TradingAccountId == tradingAccountId
                && batch.TradingAccount!.UserId == userId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<ImportBatch>> ListImportBatchesAsync(
        Guid tradingAccountId,
        Guid userId,
        CancellationToken cancellationToken) =>
        await ImportBatches
            .AsNoTracking()
            .Where(batch => batch.TradingAccountId == tradingAccountId
                && batch.TradingAccount!.UserId == userId)
            .OrderByDescending(batch => batch.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<bool> SourceExecutionKeyExistsAsync(
        Guid tradingAccountId,
        string sourceExecutionKey,
        CancellationToken cancellationToken) =>
        ImportedExecutions.AnyAsync(
            execution => execution.TradingAccountId == tradingAccountId
                && execution.SourceExecutionKey == sourceExecutionKey
                && execution.Status != ImportedExecutionStatus.Duplicate,
            cancellationToken);

    public async Task<IReadOnlySet<string>> FindExistingSourceExecutionKeysAsync(
        Guid tradingAccountId,
        IReadOnlyCollection<string> sourceExecutionKeys,
        CancellationToken cancellationToken)
    {
        if (sourceExecutionKeys.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var keys = await ImportedExecutions
            .AsNoTracking()
            .Where(execution => execution.TradingAccountId == tradingAccountId
                && sourceExecutionKeys.Contains(execution.SourceExecutionKey)
                && execution.Status != ImportedExecutionStatus.Duplicate)
            .Select(execution => execution.SourceExecutionKey)
            .ToListAsync(cancellationToken);
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    public Task<ImportBatch?> FindImportBatchForProcessingAsync(
        Guid importBatchId,
        CancellationToken cancellationToken) =>
        ImportBatches.SingleOrDefaultAsync(batch => batch.Id == importBatchId, cancellationToken);

    public async Task<IReadOnlyList<ImportedExecution>> ListParsedExecutionsAsync(
        Guid importBatchId,
        CancellationToken cancellationToken) =>
        await ImportedExecutions
            .Where(execution => execution.ImportBatchId == importBatchId
                && execution.Status == ImportedExecutionStatus.Parsed)
            .OrderBy(execution => execution.ExecutedAt)
            .ThenBy(execution => execution.SourceRowNumber)
            .ThenBy(execution => execution.SourceExecutionKey)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Trade>> ListOpenTradesForGroupingAsync(
        Guid tradingAccountId,
        CancellationToken cancellationToken) =>
        await Trades
            .Include(trade => trade.Executions)
            .Where(trade => trade.TradingAccountId == tradingAccountId
                && trade.Status == TradeStatus.Open)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public void AddWeeklyReview(WeeklyReview review) => WeeklyReviews.Add(review);

    public void AddWeeklyReviewCalculationChildren(
        IReadOnlyCollection<WeeklyReviewTradeSnapshot> snapshots,
        IReadOnlyCollection<WeeklyReviewBreakdown> breakdowns,
        IReadOnlyCollection<WeeklyReviewEquityPoint> equityPoints,
        IReadOnlyCollection<WeeklyReviewFinding> findings)
    {
        WeeklyReviewTradeSnapshots.AddRange(snapshots);
        WeeklyReviewBreakdowns.AddRange(breakdowns);
        WeeklyReviewFindings.AddRange(findings);
        WeeklyReviewEquityPoints.AddRange(equityPoints);
    }

    public Task<WeeklyReview?> FindWeeklyReviewByKeyAsync(
        Guid tradingAccountId,
        Guid userId,
        DateOnly weekStartDate,
        string timeZoneId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<WeeklyReview> query = WeeklyReviews
            .Include(review => review.TradingAccount)
            .Include(review => review.TradeSnapshots)
            .Include(review => review.Breakdowns)
            .Include(review => review.EquityPoints)
            .Include(review => review.Findings)
                .ThenInclude(finding => finding.TradeReferences)
            .AsSplitQuery();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.SingleOrDefaultAsync(
            review => review.TradingAccountId == tradingAccountId
                && review.TradingAccount!.UserId == userId
                && review.WeekStartDate == weekStartDate
                && review.TimeZoneId == timeZoneId,
            cancellationToken);
    }

    public Task<WeeklyReview?> FindWeeklyReviewAsync(
        Guid tradingAccountId,
        Guid userId,
        Guid weeklyReviewId,
        bool includeDetails,
        bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<WeeklyReview> query = WeeklyReviews.Include(review => review.TradingAccount);
        if (includeDetails)
        {
            query = query
                .Include(review => review.TradeSnapshots)
                .Include(review => review.Breakdowns)
                .Include(review => review.EquityPoints)
                .Include(review => review.Findings)
                    .ThenInclude(finding => finding.TradeReferences)
                .AsSplitQuery();
        }

        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.SingleOrDefaultAsync(
            review => review.Id == weeklyReviewId
                && review.TradingAccountId == tradingAccountId
                && review.TradingAccount!.UserId == userId,
            cancellationToken);
    }

    public async Task<(IReadOnlyList<WeeklyReview> Items, int TotalCount)> ListWeeklyReviewsAsync(
        Guid tradingAccountId,
        Guid userId,
        DateOnly? fromWeek,
        DateOnly? toWeek,
        WeeklyReviewStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = WeeklyReviews
            .AsNoTracking()
            .Include(review => review.TradingAccount)
            .Where(review => review.TradingAccountId == tradingAccountId
                && review.TradingAccount!.UserId == userId);
        if (fromWeek is not null)
        {
            query = query.Where(review => review.WeekStartDate >= fromWeek);
        }

        if (toWeek is not null)
        {
            query = query.Where(review => review.WeekStartDate <= toWeek);
        }

        if (status is not null)
        {
            query = query.Where(review => review.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(review => review.WeekStartDate)
            .ThenBy(review => review.TimeZoneId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Trade>> ListEligibleWeeklyReviewTradesAsync(
        Guid tradingAccountId,
        Guid userId,
        DateTimeOffset periodStartUtc,
        DateTimeOffset periodEndUtc,
        CancellationToken cancellationToken) =>
        await Trades
            .AsNoTracking()
            .Where(trade => trade.TradingAccountId == tradingAccountId
                && trade.TradingAccount!.UserId == userId
                && trade.Status == TradeStatus.Closed
                && trade.ClosedAt != null
                && trade.ClosedAt >= periodStartUtc
                && trade.ClosedAt < periodEndUtc)
            .Include(trade => trade.Executions)
            .Include(trade => trade.JournalEntries)
            .Include(trade => trade.TradeTags).ThenInclude(value => value.Tag)
            .Include(trade => trade.TradeMistakes).ThenInclude(value => value.TradingMistake)
            .Include(trade => trade.TradingSetup)
            .AsSplitQuery()
            .OrderBy(trade => trade.ClosedAt)
            .ThenBy(trade => trade.OpenedAt)
            .ThenBy(trade => trade.Id)
            .ToListAsync(cancellationToken);

    public async Task DeleteWeeklyReviewCalculationChildrenAsync(
        WeeklyReview review,
        CancellationToken cancellationToken)
    {
        await WeeklyReviewEquityPoints
            .Where(point => point.WeeklyReviewId == review.Id)
            .ExecuteDeleteAsync(cancellationToken);
        await WeeklyReviewBreakdowns
            .Where(breakdown => breakdown.WeeklyReviewId == review.Id)
            .ExecuteDeleteAsync(cancellationToken);
        await WeeklyReviewTradeSnapshots
            .Where(snapshot => snapshot.WeeklyReviewId == review.Id)
            .ExecuteDeleteAsync(cancellationToken);
        await WeeklyReviewFindings
            .Where(finding => finding.WeeklyReviewId == review.Id
                && finding.Source == FindingSource.StatisticsEngine)
            .ExecuteDeleteAsync(cancellationToken);

        var calculationEntries = ChangeTracker.Entries()
            .Where(entry => entry.Entity switch
            {
                WeeklyReviewTradeReference reference => review.Findings
                    .Any(finding => finding.Source == FindingSource.StatisticsEngine
                        && finding.Id == reference.WeeklyReviewFindingId),
                WeeklyReviewFinding finding => finding.WeeklyReviewId == review.Id
                    && finding.Source == FindingSource.StatisticsEngine,
                WeeklyReviewEquityPoint point => point.WeeklyReviewId == review.Id,
                WeeklyReviewBreakdown breakdown => breakdown.WeeklyReviewId == review.Id,
                WeeklyReviewTradeSnapshot snapshot => snapshot.WeeklyReviewId == review.Id,
                _ => false,
            })
            .ToArray();
        foreach (var entry in calculationEntries)
        {
            entry.State = EntityState.Detached;
        }

        review.ClearCalculationChildren();
    }

    public async Task<ITradingCoachTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken) =>
        new EfTradingCoachTransaction(await Database.BeginTransactionAsync(cancellationToken));

    public void AddWeeklyReviewAiAnalysis(WeeklyReviewAiAnalysis analysis, AgentRun run)
    {
        AgentRuns.Add(run);
        WeeklyReviewAiAnalyses.Add(analysis);
    }

    public void AddWeeklyReviewAiFindings(IReadOnlyCollection<WeeklyReviewFinding> findings) =>
        WeeklyReviewFindings.AddRange(findings);

    public Task<WeeklyReviewAiAnalysis?> FindEquivalentWeeklyReviewAiAnalysisAsync(
        Guid weeklyReviewId, string analysisKey, CancellationToken cancellationToken) =>
        WeeklyReviewAiAnalyses.Include(value => value.AgentRun)
            .Where(value => value.WeeklyReviewId == weeklyReviewId && value.AnalysisKey == analysisKey
                && (value.Status == WeeklyReviewAiAnalysisStatus.Pending
                    || value.Status == WeeklyReviewAiAnalysisStatus.Running
                    || value.Status == WeeklyReviewAiAnalysisStatus.Completed))
            .OrderByDescending(value => value.Generation)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<int> GetNextWeeklyReviewAiGenerationAsync(
        Guid weeklyReviewId, string analysisKey, CancellationToken cancellationToken) =>
        (await WeeklyReviewAiAnalyses
            .Where(value => value.WeeklyReviewId == weeklyReviewId && value.AnalysisKey == analysisKey)
            .Select(value => (int?)value.Generation)
            .MaxAsync(cancellationToken) ?? 0) + 1;

    public async Task<(IReadOnlyList<WeeklyReviewAiAnalysis> Items, int TotalCount)> ListWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = WeeklyReviewAiAnalyses.AsNoTracking().Include(value => value.AgentRun)
            .Where(value => value.WeeklyReviewId == weeklyReviewId
                && value.WeeklyReview!.TradingAccount!.UserId == userId);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(value => value.CreatedAt).ThenByDescending(value => value.Generation)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, count);
    }

    public Task<WeeklyReviewAiAnalysis?> FindWeeklyReviewAiAnalysisAsync(
        Guid tradingAccountId, Guid weeklyReviewId, Guid analysisId, Guid userId, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<WeeklyReviewAiAnalysis> query = WeeklyReviewAiAnalyses.Include(value => value.AgentRun);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == analysisId
            && value.WeeklyReviewId == weeklyReviewId
            && value.WeeklyReview!.TradingAccountId == tradingAccountId
            && value.WeeklyReview.TradingAccount!.UserId == userId, cancellationToken);
    }

    public Task<WeeklyReviewAiAnalysis?> FindWeeklyReviewAiAnalysisForProcessingAsync(
        Guid analysisId, CancellationToken cancellationToken) =>
        WeeklyReviewAiAnalyses.Include(value => value.WeeklyReview)
            .ThenInclude(value => value!.TradeSnapshots)
            .Include(value => value.AgentRun)
            .SingleOrDefaultAsync(value => value.Id == analysisId, cancellationToken);

    public Task<AgentRun?> FindAgentRunAsync(Guid runId, CancellationToken cancellationToken) =>
        AgentRuns.SingleOrDefaultAsync(value => value.Id == runId, cancellationToken);

    public async Task<AgentRun?> ClaimNextWeeklyReviewAgentRunAsync(
        string leaseOwner, DateTimeOffset now, TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var agentType = AgentType.WeeklyTradingReview.ToString();
        var pending = AgentRunStatus.Pending.ToString();
        var running = AgentRunStatus.Running.ToString();
        var candidate = await AgentRuns
            .FromSqlInterpolated($@"SELECT * FROM agent_runs
                WHERE agent_type = {agentType}
                  AND attempt_count < max_attempts
                  AND ((status = {pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                    OR (status = {running} AND lease_expires_at <= {now}))
                ORDER BY COALESCE(next_attempt_at, created_at), created_at
                FOR UPDATE SKIP LOCKED LIMIT 1")
            .SingleOrDefaultAsync(cancellationToken);
        if (candidate is null || !candidate.TryClaim(leaseOwner, now, leaseDuration))
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidate;
    }

    public async Task<IReadOnlyList<WeeklyReviewAiAnalysis>> ListCurrentWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, CancellationToken cancellationToken) =>
        await WeeklyReviewAiAnalyses.Where(value => value.WeeklyReviewId == weeklyReviewId && value.IsCurrent)
            .ToListAsync(cancellationToken);

    public async Task SupersedeWeeklyReviewAiAnalysesAsync(
        Guid weeklyReviewId, DateTimeOffset supersededAt, CancellationToken cancellationToken)
    {
        var values = await WeeklyReviewAiAnalyses
            .Where(value => value.WeeklyReviewId == weeklyReviewId && value.IsCurrent)
            .ToListAsync(cancellationToken);
        foreach (var value in values) value.Supersede(supersededAt);
    }

    public void AddWeeklyReviewAutomationSettings(WeeklyReviewAutomationSettings settings) =>
        WeeklyReviewAutomationSettings.Add(settings);

    public Task<WeeklyReviewAutomationSettings?> FindWeeklyReviewAutomationSettingsAsync(
        Guid userId, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<WeeklyReviewAutomationSettings> query = WeeklyReviewAutomationSettings
            .Include(value => value.Accounts).ThenInclude(value => value.TradingAccount);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<WeeklyReviewAutomationSettings>> ListEnabledWeeklyReviewAutomationSettingsAsync(
        CancellationToken cancellationToken) => await WeeklyReviewAutomationSettings
            .Include(value => value.Accounts).ThenInclude(value => value.TradingAccount)
            .Where(value => value.IsEnabled).OrderBy(value => value.UserId).ToListAsync(cancellationToken);

    public void AddWeeklyAutomationRun(WeeklyAutomationRun run) => WeeklyAutomationRuns.Add(run);
    public void AddScheduledJob(ScheduledJob job) => ScheduledJobs.Add(job);

    public async Task<bool> TryAddWeeklyAutomationOccurrenceAsync(WeeklyAutomationRun run, ScheduledJob job,
        CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        WeeklyAutomationRuns.Add(run);
        ScheduledJobs.Add(job);
        try
        {
            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            Entry(run).State = EntityState.Detached;
            Entry(job).State = EntityState.Detached;
            return false;
        }
    }

    public Task<bool> ScheduledJobExistsAsync(string scheduleKey, CancellationToken cancellationToken) =>
        ScheduledJobs.AnyAsync(value => value.ScheduleKey == scheduleKey, cancellationToken);

    public async Task<ScheduledJob?> ClaimNextScheduledJobAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var pending = ScheduledJobStatus.Pending.ToString();
        var running = ScheduledJobStatus.Running.ToString();
        var candidate = await ScheduledJobs.FromSqlInterpolated($@"SELECT * FROM scheduled_jobs
            WHERE attempt_count < max_attempts
              AND scheduled_for <= {now}
              AND ((status = {pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                OR (status = {running} AND lease_expires_at <= {now}))
            ORDER BY COALESCE(next_attempt_at, scheduled_for), created_at
            FOR UPDATE SKIP LOCKED LIMIT 1").SingleOrDefaultAsync(cancellationToken);
        if (candidate is null || !candidate.TryClaim(leaseOwner, now, leaseDuration))
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidate;
    }

    public Task<ScheduledJob?> FindScheduledJobAsync(Guid jobId, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<ScheduledJob> query = ScheduledJobs;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == jobId, cancellationToken);
    }

    public Task<WeeklyAutomationRun?> FindWeeklyAutomationRunForProcessingAsync(
        Guid runId, CancellationToken cancellationToken) => WeeklyAutomationRuns
            .Include(value => value.TradingAccount).SingleOrDefaultAsync(value => value.Id == runId, cancellationToken);

    public Task<WeeklyAutomationRun?> FindWeeklyAutomationRunAsync(Guid runId, Guid userId, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<WeeklyAutomationRun> query = WeeklyAutomationRuns.Include(value => value.TradingAccount);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == runId && value.UserId == userId, cancellationToken);
    }

    public Task<WeeklyAutomationRun?> FindWeeklyAutomationRunByAnalysisAsync(
        Guid analysisId, CancellationToken cancellationToken) => WeeklyAutomationRuns
            .Include(value => value.TradingAccount)
            .SingleOrDefaultAsync(value => value.WeeklyReviewAiAnalysisId == analysisId, cancellationToken);

    public async Task<(IReadOnlyList<WeeklyAutomationRun> Items, int TotalCount)> ListWeeklyAutomationRunsAsync(
        Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = WeeklyAutomationRuns.AsNoTracking().Include(value => value.TradingAccount)
            .Where(value => value.UserId == userId);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(value => value.ScheduledFor)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, count);
    }

    public Task<int> CountAutomaticAiAnalysesAsync(Guid userId, DateTimeOffset from, DateTimeOffset endExclusive,
        CancellationToken cancellationToken) => WeeklyAutomationRuns.CountAsync(value => value.UserId == userId
            && value.WeeklyReviewAiAnalysisId != null && value.StartedAt >= from && value.StartedAt < endExclusive,
            cancellationToken);

    public async Task<(decimal KnownCost, int CostedCount, int CompletedCount)> GetAiCostTotalsAsync(
        Guid userId, DateTimeOffset from, DateTimeOffset endExclusive, CancellationToken cancellationToken)
    {
        var values = await WeeklyReviewAiAnalyses.AsNoTracking().Where(value =>
                value.WeeklyReview!.TradingAccount!.UserId == userId
                && value.CreatedAt >= from && value.CreatedAt < endExclusive
                && value.Status == WeeklyReviewAiAnalysisStatus.Completed)
            .Select(value => value.AgentRun!.EstimatedCost).ToListAsync(cancellationToken);
        return (values.Where(value => value is not null).Sum(value => value!.Value),
            values.Count(value => value is not null), values.Count);
    }

    public async Task<IReadOnlyList<WeeklyReviewAiAnalysis>> ListWeeklyReviewAiAnalysesForUserAsync(
        Guid userId, DateTimeOffset from, DateTimeOffset endExclusive, CancellationToken cancellationToken) =>
        await WeeklyReviewAiAnalyses.AsNoTracking().Include(value => value.AgentRun)
            .Where(value => value.WeeklyReview!.TradingAccount!.UserId == userId
                && value.CreatedAt >= from && value.CreatedAt < endExclusive)
            .OrderBy(value => value.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<IctMarketAiAnalysis>> ListIctMarketAiAnalysesForUserAsync(
        Guid userId, DateTimeOffset fromInclusive, DateTimeOffset endExclusive,
        CancellationToken cancellationToken) => await IctMarketAiAnalyses.AsNoTracking()
        .Include(value => value.AgentRun).Where(value => value.UserId == userId
            && value.CreatedAt >= fromInclusive && value.CreatedAt < endExclusive)
        .OrderBy(value => value.CreatedAt).ToListAsync(cancellationToken);

    public void AddUserNotification(UserNotification notification) => UserNotifications.Add(notification);
    public void AddNotificationDelivery(NotificationDelivery delivery) => NotificationDeliveries.Add(delivery);

    public async Task<(IReadOnlyList<UserNotification> Items, int TotalCount)> ListUserNotificationsAsync(
        Guid userId, int page, int pageSize, bool? isRead, NotificationType? type,
        DateTimeOffset? from, DateTimeOffset? toInclusive, CancellationToken cancellationToken)
    {
        var query = UserNotifications.AsNoTracking().Where(value => value.UserId == userId);
        if (isRead is not null) query = query.Where(value => value.IsRead == isRead);
        if (type is not null) query = query.Where(value => value.Type == type);
        if (from is not null) query = query.Where(value => value.CreatedAt >= from);
        if (toInclusive is not null) query = query.Where(value => value.CreatedAt <= toInclusive);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(value => value.CreatedAt).ThenByDescending(value => value.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, count);
    }

    public Task<int> CountUnreadNotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        UserNotifications.CountAsync(value => value.UserId == userId && !value.IsRead, cancellationToken);

    public Task<UserNotification?> FindUserNotificationAsync(Guid id, Guid userId, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<UserNotification> query = UserNotifications;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<UserNotification>> ListUnreadNotificationsAsync(Guid userId,
        CancellationToken cancellationToken) => await UserNotifications
            .Where(value => value.UserId == userId && !value.IsRead).ToListAsync(cancellationToken);

    public Task<NotificationDelivery?> FindNotificationDeliveryAsync(Guid id, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<NotificationDelivery> query = NotificationDeliveries.Include(value => value.UserNotification);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    }

    public Task<string?> FindUserEmailAsync(Guid userId, CancellationToken cancellationToken) =>
        Users.Where(value => value.Id == userId).Select(value => value.Email).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> UserNotificationExistsAsync(Guid userId, NotificationType type,
        Guid? automationRunId, CancellationToken cancellationToken) => UserNotifications.AnyAsync(value =>
            value.UserId == userId && value.Type == type && value.RelatedAutomationRunId == automationRunId,
            cancellationToken);

    public async Task<IReadOnlyList<FuturesProduct>> ListFuturesProductsAsync(CancellationToken cancellationToken) =>
        await FuturesProducts.AsNoTracking().OrderBy(value => value.RootSymbol).ToListAsync(cancellationToken);

    public Task<FuturesProduct?> FindFuturesProductAsync(string rootSymbol, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<FuturesProduct> query = FuturesProducts;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.RootSymbol == rootSymbol, cancellationToken);
    }

    public async Task<IReadOnlyList<FuturesContract>> ListFuturesContractsAsync(Guid futuresProductId,
        DateTimeOffset? expirationFrom, DateTimeOffset? expirationTo, bool activeOnly, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<FuturesContract> query = FuturesContracts.Include(value => value.FuturesProduct)
            .Include(value => value.ProviderIdentities).Where(value => value.FuturesProductId == futuresProductId);
        if (expirationFrom is not null) query = query.Where(value => value.ExpirationAt >= expirationFrom);
        if (expirationTo is not null) query = query.Where(value => value.FirstTradeAt == null || value.FirstTradeAt <= expirationTo);
        if (activeOnly) query = query.Where(value => value.IsActive);
        if (!tracking) query = query.AsNoTracking();
        return await query.OrderBy(value => value.ExpirationAt).ThenBy(value => value.Symbol).ToListAsync(cancellationToken);
    }

    public Task<FuturesContract?> FindFuturesContractBySymbolAsync(string symbol, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<FuturesContract> query = FuturesContracts.Include(value => value.FuturesProduct)
            .Include(value => value.ProviderIdentities);
        if (!tracking) query = query.AsNoTracking();
        var normalized = symbol.ToUpperInvariant();
        return query.SingleOrDefaultAsync(value => value.Symbol == normalized, cancellationToken);
    }

    public Task<FuturesContract?> FindFuturesContractByProviderInstrumentAsync(string provider,
        long providerInstrumentId, DateTimeOffset at, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<FuturesContract> query = FuturesContracts.Include(value => value.FuturesProduct)
            .Include(value => value.ProviderIdentities);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.ProviderIdentities.Any(identity =>
            identity.Provider == provider && identity.ProviderInstrumentId == providerInstrumentId
            && identity.EffectiveFrom <= at && (identity.EffectiveTo == null || identity.EffectiveTo > at)), cancellationToken);
    }

    public void AddFuturesContract(FuturesContract contract) => FuturesContracts.Add(contract);
    public void AddFuturesContractProviderIdentity(FuturesContractProviderIdentity identity) =>
        FuturesContractProviderIdentities.Add(identity);
    public void AddFuturesContractRoll(FuturesContractRoll roll) => FuturesContractRolls.Add(roll);

    public async Task<IReadOnlyList<FuturesContractRoll>> ListFuturesContractRollsAsync(Guid futuresProductId,
        FuturesRollRule? rule, DateTimeOffset? effectiveFrom, DateTimeOffset? effectiveTo, CancellationToken cancellationToken)
    {
        var query = FuturesContractRolls.AsNoTracking().Include(value => value.FromContract)
            .Include(value => value.ToContract).Where(value => value.FuturesProductId == futuresProductId);
        if (rule is not null) query = query.Where(value => value.RollRule == rule);
        if (effectiveFrom is not null) query = query.Where(value => value.EffectiveAt >= effectiveFrom);
        if (effectiveTo is not null) query = query.Where(value => value.EffectiveAt <= effectiveTo);
        return await query.OrderBy(value => value.EffectiveAt).ToListAsync(cancellationToken);
    }

    public void AddMarketDataIngestionRun(MarketDataIngestionRun run) => MarketDataIngestionRuns.Add(run);
    public Task<MarketDataIngestionRun?> FindMarketDataIngestionRunAsync(Guid id, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<MarketDataIngestionRun> query = MarketDataIngestionRuns;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    }
    public async Task<IReadOnlyList<MarketDataIngestionRun>> ListMarketDataIngestionRunsAsync(int take,
        CancellationToken cancellationToken) => await MarketDataIngestionRuns.AsNoTracking()
        .OrderByDescending(value => value.CreatedAt).Take(take).ToListAsync(cancellationToken);

    public void AddMarketBar(MarketBar bar) => MarketBars.Add(bar);
    public async Task<bool> TryAddMarketBarAsync(MarketBar bar, CancellationToken cancellationToken)
    {
        MarketBars.Add(bar);
        try { await SaveChangesAsync(cancellationToken); return true; }
        catch (DbUpdateException)
        {
            Entry(bar).State = EntityState.Detached;
            var duplicateExists = await MarketBars.AsNoTracking().AnyAsync(value =>
                value.FuturesContractId == bar.FuturesContractId
                && value.Timeframe == bar.Timeframe
                && value.OpenTimeUtc == bar.OpenTimeUtc, cancellationToken);
            if (duplicateExists) return false;
            throw;
        }
    }
    public void AddMarketBarRevision(MarketBarRevision revision) => MarketBarRevisions.Add(revision);
    public Task<MarketBar?> FindMarketBarAsync(Guid futuresContractId, MarketTimeframe timeframe,
        DateTimeOffset openTimeUtc, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<MarketBar> query = MarketBars;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.FuturesContractId == futuresContractId
            && value.Timeframe == timeframe && value.OpenTimeUtc == openTimeUtc, cancellationToken);
    }
    public async Task<IReadOnlyList<MarketBar>> ListMarketBarsAsync(Guid? futuresProductId,
        Guid? futuresContractId, MarketTimeframe timeframe, DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        int take, CancellationToken cancellationToken)
    {
        var query = MarketBars.AsNoTracking().Include(value => value.FuturesProduct)
            .Include(value => value.FuturesContract).Where(value => value.Timeframe == timeframe
                && value.OpenTimeUtc >= fromInclusive && value.OpenTimeUtc < toExclusive);
        if (futuresProductId is not null) query = query.Where(value => value.FuturesProductId == futuresProductId);
        if (futuresContractId is not null) query = query.Where(value => value.FuturesContractId == futuresContractId);
        return await query.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.FuturesContractId)
            .Take(take).ToListAsync(cancellationToken);
    }
    public Task<int> CountMarketBarRevisionsAsync(Guid marketBarId, CancellationToken cancellationToken) =>
        MarketBarRevisions.CountAsync(value => value.MarketBarId == marketBarId, cancellationToken);
    public Task<DateTimeOffset?> GetLatestMarketBarTimeAsync(string rootSymbol, CancellationToken cancellationToken) =>
        MarketBars.Where(value => value.FuturesProduct!.RootSymbol == rootSymbol)
            .MaxAsync(value => (DateTimeOffset?)value.OpenTimeUtc, cancellationToken);
    public Task<int> CountMarketBarsByQualityAsync(MarketDataQualityStatus quality,
        CancellationToken cancellationToken) => MarketBars.CountAsync(value => value.QualityStatus == quality, cancellationToken);

    public void AddMarketDataGap(MarketDataGap gap) => MarketDataGaps.Add(gap);
    public Task<bool> MarketDataGapExistsAsync(Guid futuresContractId, MarketTimeframe timeframe,
        DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken) =>
        MarketDataGaps.AnyAsync(value => value.FuturesContractId == futuresContractId
            && value.Timeframe == timeframe && value.FromUtc == fromInclusive && value.ToUtc == toExclusive, cancellationToken);
    public Task<MarketDataGap?> FindMarketDataGapAsync(Guid id, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<MarketDataGap> query = MarketDataGaps.Include(value => value.FuturesContract)
            .ThenInclude(value => value!.FuturesProduct);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    }
    public async Task<IReadOnlyList<MarketDataGap>> ListMarketDataGapsAsync(MarketDataGapStatus? status,
        int take, CancellationToken cancellationToken)
    {
        IQueryable<MarketDataGap> query = MarketDataGaps.AsNoTracking().Include(value => value.FuturesContract)
            .ThenInclude(value => value!.FuturesProduct);
        if (status is not null) query = query.Where(value => value.Status == status);
        return await query.OrderByDescending(value => value.DetectedAt).Take(take).ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<MarketCalendarOverride>> ListMarketCalendarOverridesAsync(string product,
        DateOnly fromInclusive, DateOnly toInclusive, CancellationToken cancellationToken) => await MarketCalendarOverrides.AsNoTracking()
        .Where(value => value.Product == product && value.Date >= fromInclusive && value.Date <= toInclusive)
        .OrderBy(value => value.Date).ToListAsync(cancellationToken);

    public void AddMarketDataJob(MarketDataJob job) => MarketDataJobs.Add(job);
    public Task<MarketDataJob?> FindMarketDataJobAsync(Guid id, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<MarketDataJob> query = MarketDataJobs;
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    }
    public async Task<MarketDataJob?> ClaimNextMarketDataJobAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var pending = MarketDataJobStatus.Pending.ToString(); var running = MarketDataJobStatus.Running.ToString();
        var candidate = await MarketDataJobs.FromSqlInterpolated($@"SELECT * FROM market_data_jobs
            WHERE attempt_count < max_attempts AND scheduled_for <= {now}
              AND ((status = {pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                OR (status = {running} AND lease_expires_at <= {now}))
            ORDER BY COALESCE(next_attempt_at, scheduled_for), created_at
            FOR UPDATE SKIP LOCKED LIMIT 1").SingleOrDefaultAsync(cancellationToken);
        if (candidate is null || !candidate.TryClaim(leaseOwner, now, leaseDuration))
        { await transaction.CommitAsync(cancellationToken); return null; }
        await SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); return candidate;
    }
    public async Task<IReadOnlyList<MarketDataJob>> ListMarketDataJobsAsync(int take,
        CancellationToken cancellationToken) => await MarketDataJobs.AsNoTracking()
        .OrderByDescending(value => value.CreatedAt).Take(take).ToListAsync(cancellationToken);

    public void AddIctAnalysisRun(IctAnalysisRun run) => IctAnalysisRuns.Add(run);
    public Task<IctAnalysisRun?> FindIctAnalysisRunAsync(Guid id, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<IctAnalysisRun> query = IctAnalysisRuns.Include(value => value.Warnings);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    }
    public Task<IctAnalysisRun?> FindCompletedIctAnalysisRunByHashAsync(string rootSymbol,
        string analysisInputHash, Guid requestedByUserId, CancellationToken cancellationToken) => IctAnalysisRuns.AsNoTracking()
        .Include(value => value.Warnings)
        .Where(value => value.RootSymbol == rootSymbol && value.AnalysisInputHash == analysisInputHash
            && value.RequestedByUserId == requestedByUserId && !value.IsStale
            && (value.Status == IctAnalysisRunStatus.Completed
                || value.Status == IctAnalysisRunStatus.CompletedWithWarnings))
        .OrderByDescending(value => value.CompletedAt).FirstOrDefaultAsync(cancellationToken);
    public async Task<IctAnalysisRun?> ClaimNextIctAnalysisRunAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var pending = IctAnalysisRunStatus.Pending.ToString(); var running = IctAnalysisRunStatus.Running.ToString();
        var candidate = await IctAnalysisRuns.FromSqlInterpolated($@"SELECT * FROM ict_analysis_runs
            WHERE attempt_count < max_attempts
              AND ((status = {pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                OR (status = {running} AND lease_expires_at <= {now}))
            ORDER BY COALESCE(next_attempt_at, created_at), created_at
            FOR UPDATE SKIP LOCKED LIMIT 1").SingleOrDefaultAsync(cancellationToken);
        if (candidate is null || !candidate.TryClaim(leaseOwner, now, leaseDuration))
        { await transaction.CommitAsync(cancellationToken); return null; }
        await SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); return candidate;
    }
    public void AddIctFeature(IctFeature feature) => IctFeatures.Add(feature);
    public void AddIctFeatureBarReference(IctFeatureBarReference reference) => IctFeatureBarReferences.Add(reference);
    public void AddIctFeatureSourceReference(IctFeatureSourceReference reference) => IctFeatureSourceReferences.Add(reference);
    public void AddLiquidityPool(LiquidityPool pool) => IctLiquidityPools.Add(pool);
    public void AddIctSessionRange(IctSessionRange range) => IctSessionRanges.Add(range);
    public void AddIctScenario(IctScenario scenario) => IctScenarios.Add(scenario);
    public void AddIctScenarioFactor(IctScenarioFactor factor) => IctScenarioFactors.Add(factor);
    public void AddIctScenarioObjective(IctScenarioObjective objective) => IctScenarioObjectives.Add(objective);
    public void AddIctScenarioFeatureReference(IctScenarioFeatureReference reference) => IctScenarioFeatureReferences.Add(reference);
    public void AddIctScenarioOutcome(IctScenarioOutcome outcome) => IctScenarioOutcomes.Add(outcome);
    public void AddIctAnalysisWarning(IctAnalysisWarning warning) => IctAnalysisWarnings.Add(warning);
    public async Task<(IReadOnlyList<IctFeature> Items, int TotalCount)> ListIctFeaturesAsync(Guid analysisId,
        IctFeatureType? featureType, IctDirection? direction, MarketTimeframe? timeframe,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctFeatureState? state, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        IQueryable<IctFeature> query = IctFeatures.AsNoTracking().Where(value => value.IctAnalysisRunId == analysisId);
        if (featureType is not null) query = query.Where(value => value.FeatureType == featureType);
        if (direction is not null) query = query.Where(value => value.Direction == direction);
        if (timeframe is not null) query = query.Where(value => value.Timeframe == timeframe);
        if (from is not null) query = query.Where(value => value.DetectedAtUtc >= from);
        if (toInclusive is not null) query = query.Where(value => value.DetectedAtUtc <= toInclusive);
        if (state is not null) query = query.Where(value => value.State == state);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(value => value.DetectedAtUtc).ThenBy(value => value.FeatureType)
            .ThenBy(value => value.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, count);
    }
    public Task<IctFeature?> FindIctFeatureAsync(Guid featureId, bool includeDetails,
        CancellationToken cancellationToken)
    {
        IQueryable<IctFeature> query = IctFeatures.AsNoTracking();
        if (includeDetails) query = query.AsSplitQuery().Include(value => value.IctAnalysisRun)
            .Include(value => value.BarReferences).ThenInclude(value => value.MarketBar)
            .ThenInclude(value => value!.FuturesContract).Include(value => value.SourceReferences)
            .ThenInclude(value => value.SourceFeature).Include(value => value.ScenarioReferences);
        return query.SingleOrDefaultAsync(value => value.Id == featureId, cancellationToken);
    }
    public async Task<(IReadOnlyList<IctScenario> Items, int TotalCount)> ListIctScenariosAsync(Guid analysisId,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctDirection? direction, IctScenarioState? state,
        int? minimumScore, string? modelCode, string? sessionCode, DayOfWeek? weekday,
        bool? htfAligned, bool? smtPresent, bool? fvgPresent, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        IQueryable<IctScenario> query = IctScenarios.AsNoTracking().Where(value => value.IctAnalysisRunId == analysisId);
        if (from is not null) query = query.Where(value => value.EvaluatedAtUtc >= from);
        if (toInclusive is not null) query = query.Where(value => value.EvaluatedAtUtc <= toInclusive);
        if (direction is not null) query = query.Where(value => value.Direction == direction);
        if (state is not null) query = query.Where(value => value.State == state);
        if (minimumScore is not null) query = query.Where(value => value.Score >= minimumScore);
        if (!string.IsNullOrWhiteSpace(modelCode)) query = query.Where(value => value.ModelCode == modelCode);
        if (!string.IsNullOrWhiteSpace(sessionCode)) query = query.Where(value => value.SessionCode == sessionCode);
        if (weekday is not null) query = query.Where(value => value.EvaluatedAtUtc.DayOfWeek == weekday);
        if (htfAligned is not null) query = query.Where(value => value.HtfAligned == htfAligned);
        if (smtPresent is not null) query = query.Where(value => value.SmtPresent == smtPresent);
        if (fvgPresent is not null) query = query.Where(value => value.FvgPresent == fvgPresent);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.AsSplitQuery().Include(value => value.Factors).Include(value => value.Objectives)
            .OrderBy(value => value.EvaluatedAtUtc).ThenBy(value => value.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, count);
    }
    public async Task<IReadOnlyList<IctScenarioOutcome>> ListIctScenarioOutcomesAsync(Guid analysisId,
        CancellationToken cancellationToken) => await IctScenarioOutcomes.AsNoTracking()
        .Where(value => value.IctScenario!.IctAnalysisRunId == analysisId).ToListAsync(cancellationToken);
    public Task<IctAnalysisRun?> FindLatestIctAnalysisAtAsync(string rootSymbol, DateTimeOffset timestamp,
        Guid requestedByUserId, CancellationToken cancellationToken) => IctAnalysisRuns.AsNoTracking()
        .Where(value => value.RootSymbol == rootSymbol && value.FromUtc <= timestamp && value.ToUtc >= timestamp
            && value.RequestedByUserId == requestedByUserId && !value.IsStale
            && (value.Status == IctAnalysisRunStatus.Completed
                || value.Status == IctAnalysisRunStatus.CompletedWithWarnings))
        .OrderByDescending(value => value.CompletedAt).FirstOrDefaultAsync(cancellationToken);
    public Task<IctAnalysisRun?> FindActiveIctAnalysisAtAsync(string rootSymbol, DateTimeOffset timestamp,
        Guid requestedByUserId, CancellationToken cancellationToken) => IctAnalysisRuns.AsNoTracking()
        .Where(value => value.RootSymbol == rootSymbol && value.FromUtc <= timestamp && value.ToUtc >= timestamp
            && value.RequestedByUserId == requestedByUserId && !value.IsStale
            && (value.Status == IctAnalysisRunStatus.Pending || value.Status == IctAnalysisRunStatus.Running))
        .OrderByDescending(value => value.CreatedAt).FirstOrDefaultAsync(cancellationToken);
    public Task<IctAnalysisRun?> FindIctAnalysisRunForAiAsync(Guid id, CancellationToken cancellationToken) =>
        IctAnalysisRuns.AsNoTracking().AsSplitQuery()
            .Include(value => value.Warnings)
            .Include(value => value.Features).ThenInclude(value => value.SourceReferences)
            .Include(value => value.Scenarios).ThenInclude(value => value.Factors)
            .Include(value => value.Scenarios).ThenInclude(value => value.Objectives)
            .Include(value => value.Scenarios).ThenInclude(value => value.FeatureReferences)
            .Include(value => value.Scenarios).ThenInclude(value => value.Outcome)
            .SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
    public Task<MarketBar?> FindLatestMarketBarAtAsync(string rootSymbol, DateTimeOffset timestamp,
        CancellationToken cancellationToken) => MarketBars.AsNoTracking()
        .Include(value => value.FuturesContract).Include(value => value.FuturesProduct)
        .Where(value => value.FuturesProduct!.RootSymbol == rootSymbol
            && value.Timeframe == MarketTimeframe.OneMinute && value.CloseTimeUtc <= timestamp)
        .OrderByDescending(value => value.CloseTimeUtc).ThenByDescending(value => value.ProviderUpdatedAt)
        .FirstOrDefaultAsync(cancellationToken);
    public async Task<int> MarkOverlappingIctAnalysisRunsStaleAsync(DateTimeOffset barOpenTimeUtc,
        DateTimeOffset now, string reason, CancellationToken cancellationToken)
    {
        var runs = await IctAnalysisRuns.Where(value => !value.IsStale && value.FromUtc <= barOpenTimeUtc
            && value.ToUtc > barOpenTimeUtc && (value.Status == IctAnalysisRunStatus.Completed
                || value.Status == IctAnalysisRunStatus.CompletedWithWarnings)).ToListAsync(cancellationToken);
        foreach (var run in runs) run.MarkStale(now, reason);
        if (runs.Count > 0)
        {
            var ids = runs.Select(value => value.Id).ToArray();
            var analyses = await IctMarketAiAnalyses.Where(value => !value.IsStale
                && value.Sources.Any(source => ids.Contains(source.IctAnalysisRunId)))
                .ToListAsync(cancellationToken);
            foreach (var analysis in analyses) analysis.MarkStale(now, reason);
        }
        return runs.Count;
    }

    public void AddIctMarketAiAnalysis(IctMarketAiAnalysis analysis, AgentRun run,
        IReadOnlyCollection<IctMarketAiAnalysisIctRun> sources)
    {
        AgentRuns.Add(run);
        IctMarketAiAnalyses.Add(analysis);
        IctMarketAiAnalysisIctRuns.AddRange(sources);
    }

    public Task<IctMarketAiAnalysis?> FindEquivalentIctMarketAiAnalysisAsync(Guid userId,
        string analysisKey, CancellationToken cancellationToken) => IctMarketAiAnalyses.AsNoTracking()
        .Include(value => value.AgentRun).Include(value => value.Sources)
        .Where(value => value.UserId == userId && value.AnalysisKey == analysisKey
            && !value.IsStale && value.Status != IctMarketAiAnalysisStatus.Failed
            && value.Status != IctMarketAiAnalysisStatus.Cancelled
            && value.Status != IctMarketAiAnalysisStatus.Superseded)
        .OrderByDescending(value => value.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    public async Task<int> GetNextIctMarketAiGenerationAsync(Guid userId, string analysisKey,
        CancellationToken cancellationToken) => (await IctMarketAiAnalyses
        .Where(value => value.UserId == userId && value.AnalysisKey == analysisKey)
        .MaxAsync(value => (int?)value.Generation, cancellationToken) ?? 0) + 1;

    public async Task<(IReadOnlyList<IctMarketAiAnalysis> Items, int TotalCount)> ListIctMarketAiAnalysesAsync(
        Guid userId, DateTimeOffset? fromInclusive, DateTimeOffset? toInclusive, IctMarketAiAnalysisStatus? status,
        WeeklyReviewAiOutputLanguage? language, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = IctMarketAiAnalyses.AsNoTracking().Include(value => value.AgentRun)
            .Where(value => value.UserId == userId);
        if (fromInclusive is not null) query = query.Where(value => value.AsOfUtc >= fromInclusive);
        if (toInclusive is not null) query = query.Where(value => value.AsOfUtc <= toInclusive);
        if (status is not null) query = query.Where(value => value.Status == status);
        if (language is not null) query = query.Where(value => value.OutputLanguage == language);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(value => value.AsOfUtc)
            .ThenByDescending(value => value.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<IctMarketAiAnalysis?> FindIctMarketAiAnalysisAsync(Guid id, Guid userId, bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<IctMarketAiAnalysis> query = IctMarketAiAnalyses.AsSplitQuery()
            .Include(value => value.AgentRun).Include(value => value.Sources);
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(value => value.Id == id && value.UserId == userId,
            cancellationToken);
    }

    public Task<IctMarketAiAnalysis?> FindIctMarketAiAnalysisForProcessingAsync(Guid id,
        CancellationToken cancellationToken) => IctMarketAiAnalyses.AsSplitQuery()
        .Include(value => value.AgentRun).Include(value => value.Sources)
        .ThenInclude(value => value.IctAnalysisRun)
        .SingleOrDefaultAsync(value => value.Id == id, cancellationToken);

    public async Task<AgentRun?> ClaimNextIctMarketAgentRunAsync(string leaseOwner, DateTimeOffset now,
        TimeSpan leaseDuration, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var pending = AgentRunStatus.Pending.ToString();
        var running = AgentRunStatus.Running.ToString();
        var agentType = AgentType.DailyMarketAnalysis.ToString();
        var candidate = await AgentRuns.FromSqlInterpolated($@"SELECT * FROM agent_runs
            WHERE agent_type = {agentType} AND attempt_count < max_attempts
              AND ((status = {pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                OR (status = {running} AND lease_expires_at <= {now}))
            ORDER BY COALESCE(next_attempt_at, created_at), created_at
            FOR UPDATE SKIP LOCKED LIMIT 1").SingleOrDefaultAsync(cancellationToken);
        if (candidate is null || !candidate.TryClaim(leaseOwner, now, leaseDuration))
        { await transaction.CommitAsync(cancellationToken); return null; }
        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidate;
    }

    public async Task<IReadOnlyList<IctMarketAiAnalysis>> ListCurrentIctMarketAiAnalysesAsync(Guid userId,
        DateTimeOffset asOfUtc, CancellationToken cancellationToken) => await IctMarketAiAnalyses
        .Where(value => value.UserId == userId && value.AsOfUtc == asOfUtc && value.IsCurrent)
        .ToListAsync(cancellationToken);

    public async Task<int> MarkIctMarketAiAnalysesStaleForSourceRunsAsync(
        IReadOnlyCollection<Guid> sourceRunIds, DateTimeOffset now, string reason,
        CancellationToken cancellationToken)
    {
        if (sourceRunIds.Count == 0) return 0;
        var values = await IctMarketAiAnalyses.Where(value => !value.IsStale
            && value.Sources.Any(source => sourceRunIds.Contains(source.IctAnalysisRunId)))
            .ToListAsync(cancellationToken);
        foreach (var value in values) value.MarkStale(now, reason);
        return values.Count;
    }

    public async Task<int> MarkIctMarketAiAnalysesStaleForRecalculationAsync(IctAnalysisRun newRun,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var oldRunIds = await IctAnalysisRuns.AsNoTracking().Where(value => value.Id != newRun.Id
                && value.RequestedByUserId == newRun.RequestedByUserId
                && value.RootSymbol == newRun.RootSymbol && value.FromUtc < newRun.ToUtc
                && value.ToUtc > newRun.FromUtc
                && (value.Status == IctAnalysisRunStatus.Completed
                    || value.Status == IctAnalysisRunStatus.CompletedWithWarnings))
            .Select(value => value.Id).ToArrayAsync(cancellationToken);
        return await MarkIctMarketAiAnalysesStaleForSourceRunsAsync(oldRunIds, now,
            $"A newer {newRun.RootSymbol} deterministic ICT analysis replaced source evidence.",
            cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>().ToTable("identity_users");
        builder.Entity<IdentityRole<Guid>>().ToTable("identity_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("identity_user_claims");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("identity_user_roles");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("identity_user_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("identity_role_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("identity_user_tokens");
        builder.ApplyConfigurationsFromAssembly(typeof(TradingCoachDbContext).Assembly);

        builder.Entity<TradingAccount>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(account => account.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Tag>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(tag => tag.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TradingSetup>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(setup => setup.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TradingMistake>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(mistake => mistake.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TradeChangeAudit>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(audit => audit.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Trade>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(trade => trade.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WeeklyReviewAutomationSettings>()
            .HasOne<ApplicationUser>().WithOne().HasForeignKey<WeeklyReviewAutomationSettings>(value => value.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WeeklyAutomationRun>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ScheduledJob>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<UserNotification>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MarketDataIngestionRun>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MarketDataJob>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<IctMarketAiAnalysis>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(value => value.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
