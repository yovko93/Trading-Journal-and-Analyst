using System.Text.Json;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewService(
    ITradingCoachDbContext dbContext,
    IClock clock,
    ICurrentUser currentUser,
    TradeStatisticsCalculator tradeStatisticsCalculator,
    IWeeklyStatisticsCalculator weeklyStatisticsCalculator,
    IWeeklyEquityCurveCalculator equityCurveCalculator,
    IWeeklyBreakdownGenerator breakdownGenerator,
    IWeeklyPatternDetector patternDetector,
    IWeeklyInputHasher inputHasher) : IWeeklyReviewService
{
    public async Task<WeeklyReviewGenerationResult> GenerateAsync(
        GenerateWeeklyReviewCommand command,
        CancellationToken cancellationToken) =>
        await GenerateForUserAsync(GetRequiredUserId(), command, cancellationToken);

    public async Task<WeeklyReviewGenerationResult> GenerateForUserAsync(
        Guid userId,
        GenerateWeeklyReviewCommand command,
        CancellationToken cancellationToken)
    {
        var account = await dbContext.FindTradingAccountAsync(
            command.TradingAccountId,
            userId,
            cancellationToken)
            ?? throw new EntityNotFoundException(nameof(TradingAccount), command.TradingAccountId);
        var period = WeeklyPeriodResolver.Resolve(command.WeekStartDate, command.TimeZoneId);
        if (period.PeriodEndUtc > clock.UtcNow)
        {
            throw new DomainValidationException("Only completed trading weeks can be reviewed.");
        }

        var sourceTrades = await dbContext.ListEligibleWeeklyReviewTradesAsync(
            account.Id,
            userId,
            period.PeriodStartUtc,
            period.PeriodEndUtc,
            cancellationToken);
        var (inputs, inputWarnings) = BuildInputs(sourceTrades);
        var inputHash = inputHasher.Calculate(inputs);
        var existing = await dbContext.FindWeeklyReviewByKeyAsync(
            account.Id,
            userId,
            period.WeekStartDate,
            period.TimeZoneId,
            tracking: true,
            cancellationToken);
        if (existing is not null
            && !command.ForceRecalculate
            && existing.Status == WeeklyReviewStatus.StatisticsCompleted
            && existing.CalculationVersion == WeeklyStatisticsVersions.Current
            && existing.InputHash == inputHash)
        {
            return new(MapDetails(existing, account), Created: false, Recalculated: false);
        }

        var created = existing is null;
        var review = existing ?? new WeeklyReview(
            account.Id,
            period.WeekStartDate,
            period.WeekEndDate,
            period.TimeZoneId,
            period.PeriodStartUtc,
            period.PeriodEndUtc,
            WeeklyStatisticsVersions.Current,
            inputHash,
            clock.UtcNow);
        WeeklyStatisticsResult statistics;
        string[] warnings;
        WeeklyReviewTradeSnapshot[] snapshots;
        WeeklyReviewBreakdown[] persistedBreakdowns;
        WeeklyReviewEquityPoint[] equityPoints;
        WeeklyReviewFinding[] findings;
        try
        {
            var context = new WeeklyStatisticsContext(period.TimeZone, BalanceBaseline: null);
            statistics = weeklyStatisticsCalculator.Calculate(inputs, context);
            var breakdowns = breakdownGenerator.Generate(inputs, context);
            var equity = equityCurveCalculator.Calculate(inputs, balanceBaseline: null);
            var patterns = patternDetector.Detect(statistics, breakdowns, inputs, period.TimeZone);
            warnings = inputWarnings.Concat(statistics.Warnings).Distinct(StringComparer.Ordinal).ToArray();
            snapshots = inputs.Select(input => CreateSnapshot(review.Id, input)).ToArray();
            var snapshotsByTrade = snapshots.ToDictionary(snapshot => snapshot.TradeId);
            persistedBreakdowns = breakdowns.Select(item => CreateBreakdown(review.Id, item)).ToArray();
            equityPoints = equity.Select(item => new WeeklyReviewEquityPoint(
                review.Id,
                snapshotsByTrade[item.TradeId].Id,
                item.Sequence,
                item.Timestamp,
                item.TradeNetProfitLoss,
                item.CumulativeNetProfitLoss,
                item.RunningPeak,
                item.Drawdown,
                item.DrawdownPercent,
                clock.UtcNow)).ToArray();
            findings = patterns.Select(pattern => CreateFinding(review.Id, pattern)).ToArray();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                review.MarkFailed("Weekly statistics calculation failed.");
                if (created)
                {
                    dbContext.AddWeeklyReview(review);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // Preserve the original calculation exception if failure-state persistence is unavailable.
            }

            throw;
        }

        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        try
        {
            if (created)
            {
                dbContext.AddWeeklyReview(review);
            }
            else
            {
                await dbContext.SupersedeWeeklyReviewAiAnalysesAsync(review.Id, clock.UtcNow, cancellationToken);
                await dbContext.DeleteWeeklyReviewCalculationChildrenAsync(review, cancellationToken);
            }

            review.StartStatistics(WeeklyStatisticsVersions.Current, inputHash);
            review.ReplaceCalculationChildren(snapshots, persistedBreakdowns, equityPoints, findings);
            dbContext.AddWeeklyReviewCalculationChildren(
                snapshots,
                persistedBreakdowns,
                equityPoints,
                findings);
            review.CompleteStatistics(
                MapStatistics(statistics),
                WeeklyStatisticsVersions.Current,
                inputHash,
                warnings.Length == 0 ? null : JsonSerializer.Serialize(warnings),
                clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return new(MapDetails(review, account), created, Recalculated: !created);
    }

    public async Task<WeeklyReviewDetailsModel?> GetAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await FindOwnedReviewAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        return review is null ? null : MapDetails(review);
    }

    public async Task<WeeklyReviewDetailsModel?> GetForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await dbContext.FindWeeklyReviewAsync(
            tradingAccountId, userId, weeklyReviewId, includeDetails: true, tracking: false, cancellationToken);
        return review is null ? null : MapDetails(review);
    }

    public async Task<PagedResult<WeeklyReviewSummaryModel>> GetForAccountAsync(
        WeeklyReviewQuery query,
        CancellationToken cancellationToken)
    {
        var userId = GetRequiredUserId();
        var account = await dbContext.FindTradingAccountAsync(query.TradingAccountId, userId, cancellationToken);
        if (account is null)
        {
            throw new EntityNotFoundException(nameof(TradingAccount), query.TradingAccountId);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (items, count) = await dbContext.ListWeeklyReviewsAsync(
            query.TradingAccountId,
            userId,
            query.FromWeek,
            query.ToWeek,
            query.Status,
            page,
            pageSize,
            cancellationToken);
        return new(items.Select(review => MapSummary(review)).ToArray(), page, pageSize, count);
    }

    public async Task<PagedResult<WeeklyReviewTradeSnapshotModel>?> GetTradesAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var review = await FindOwnedReviewAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        if (review is null)
        {
            return null;
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var ordered = review.TradeSnapshots
            .OrderBy(snapshot => snapshot.ClosedAt)
            .ThenBy(snapshot => snapshot.OpenedAt)
            .ThenBy(snapshot => snapshot.TradeId)
            .ToArray();
        return new(
            ordered.Skip((page - 1) * pageSize).Take(pageSize).Select(Map).ToArray(),
            page,
            pageSize,
            ordered.Length);
    }

    public async Task<IReadOnlyList<WeeklyReviewBreakdownModel>?> GetBreakdownsAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyBreakdownDimension? dimension,
        CancellationToken cancellationToken)
    {
        var review = await FindOwnedReviewAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        return review is null
            ? null
            : review.Breakdowns
                .Where(item => dimension is null || item.Dimension == dimension)
                .OrderBy(item => item.Dimension)
                .ThenBy(item => item.Key)
                .Select(Map)
                .ToArray();
    }

    public async Task<IReadOnlyList<WeeklyReviewEquityPointModel>?> GetEquityCurveAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await FindOwnedReviewAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        return review is null
            ? null
            : review.EquityPoints.OrderBy(point => point.Sequence).Select(Map).ToArray();
    }

    public async Task<IReadOnlyList<WeeklyReviewFindingModel>?> GetFindingsAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await FindOwnedReviewAsync(tradingAccountId, weeklyReviewId, cancellationToken);
        return review is null
            ? null
            : review.Findings.OrderBy(finding => finding.FindingType).ThenBy(finding => finding.Title).Select(Map).ToArray();
    }

    private Task<WeeklyReview?> FindOwnedReviewAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken) =>
        dbContext.FindWeeklyReviewAsync(
            tradingAccountId,
            GetRequiredUserId(),
            weeklyReviewId,
            includeDetails: true,
            tracking: false,
            cancellationToken);

    private (IReadOnlyList<WeeklyTradeInput> Inputs, IReadOnlyList<string> Warnings) BuildInputs(
        IEnumerable<Trade> trades)
    {
        var inputs = new List<WeeklyTradeInput>();
        var warnings = new List<string>();
        foreach (var trade in trades)
        {
            var statistics = tradeStatisticsCalculator.Calculate(
                trade.Instrument,
                trade.Direction,
                trade.Executions.Select(execution => new TradeCalculationExecution(
                    execution.Side,
                    execution.ExecutionType,
                    execution.Price,
                    execution.Quantity,
                    execution.Commission,
                    execution.Fees,
                    execution.ExecutedAt)).ToArray());
            if (trade.ClosedAt is null
                || statistics.GrossProfitLoss is null
                || statistics.NetProfitLoss is null
                || statistics.EnteredQuantity <= 0m
                || statistics.ExitedQuantity <= 0m)
            {
                warnings.Add($"Trade {trade.Id:D} was excluded because realized execution performance was unavailable.");
                continue;
            }

            var journal = WeeklyJournalAggregator.Select(trade.JournalEntries);
            var journalText = trade.JournalEntries.Where(entry => !entry.IsDeleted)
                .OrderByDescending(entry => entry.CreatedAt)
                .Select(entry => entry.Content)
                .FirstOrDefault();
            var (notes, notesTruncated) = Truncate(trade.Notes, 2000);
            var (classificationNotes, classificationNotesTruncated) = Truncate(trade.ClassificationNotes, 2000);
            var (journalExcerpt, journalExcerptTruncated) = Truncate(journalText, 2000);
            var (setupDescription, setupDescriptionTruncated) = Truncate(trade.TradingSetup?.Description, 2000);
            var duration = (decimal)(trade.ClosedAt.Value - trade.OpenedAt).TotalMinutes;
            var rMultiple = trade.RMultiple
                ?? (trade.PlannedRiskAmount is > 0m
                    ? statistics.NetProfitLoss.Value / trade.PlannedRiskAmount.Value
                    : null);
            inputs.Add(new(
                trade.Id,
                trade.TradingAccountId,
                trade.Instrument,
                trade.ContractSymbol,
                trade.Direction,
                trade.Session,
                trade.HigherTimeframeBias,
                trade.SetupName,
                trade.FollowedTradingPlan,
                trade.OpenedAt,
                trade.ClosedAt.Value,
                Round(statistics.EnteredQuantity, 4),
                Round(statistics.ExitedQuantity, 4),
                Round(statistics.AverageEntryPrice, 6),
                Round(statistics.AverageExitPrice, 6),
                Round(statistics.GrossProfitLoss.Value, 2),
                Round(statistics.TotalCommission, 2),
                Round(statistics.TotalFees, 2),
                Round(statistics.NetProfitLoss.Value, 2),
                Round(trade.PlannedRiskAmount, 2),
                Round(rMultiple, 6),
                Round(duration, 4),
                journal.PrimaryEmotion,
                journal.ConfidenceScore,
                journal.DisciplineScore,
                trade.TradeTags.Where(value => value.Tag is not null)
                    .Select(value => value.Tag!.Name).OrderBy(value => value, StringComparer.Ordinal).ToArray(),
                trade.TradeMistakes.Where(value => value.TradingMistake is not null)
                    .Select(value => $"{value.TradingMistake!.Name}|{value.Severity}|{value.Notes}")
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray(),
                notes,
                notesTruncated,
                journalExcerpt,
                journalExcerptTruncated,
                classificationNotes,
                classificationNotesTruncated,
                setupDescription,
                setupDescriptionTruncated));
        }

        return (
            inputs.OrderBy(input => input.ClosedAt)
                .ThenBy(input => input.OpenedAt)
                .ThenBy(input => input.TradeId)
                .ToArray(),
            warnings);
    }

    private static decimal Round(decimal value, int decimals) =>
        decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static decimal? Round(decimal? value, int decimals) =>
        value is null ? null : Round(value.Value, decimals);

    private WeeklyReviewTradeSnapshot CreateSnapshot(Guid reviewId, WeeklyTradeInput input) =>
        new(
            reviewId,
            input.TradeId,
            input.TradingAccountId,
            input.Instrument,
            input.ContractSymbol,
            input.Direction,
            input.Session,
            input.HigherTimeframeBias,
            input.SetupName,
            input.FollowedTradingPlan,
            input.OpenedAt,
            input.ClosedAt,
            input.EnteredQuantity,
            input.ExitedQuantity,
            input.AverageEntryPrice,
            input.AverageExitPrice,
            input.GrossProfitLoss,
            input.Commission,
            input.Fees,
            input.NetProfitLoss,
            input.PlannedRiskAmount,
            input.RMultiple,
            input.DurationMinutes,
            input.PrimaryEmotion,
            input.ConfidenceScore,
            input.DisciplineScore,
            clock.UtcNow,
            System.Text.Json.JsonSerializer.Serialize(input.Tags ?? []),
            System.Text.Json.JsonSerializer.Serialize(input.Mistakes ?? []),
            input.Notes,
            input.NotesTruncated,
            input.JournalExcerpt,
            input.JournalExcerptTruncated,
            input.ClassificationNotes,
            input.ClassificationNotesTruncated,
            input.SetupDescription,
            input.SetupDescriptionTruncated);

    private static (string? Text, bool Truncated) Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return (null, false);
        var clean = value.Trim();
        var builder = new StringBuilder(Math.Min(clean.Length, maximumLength));
        var count = 0;
        foreach (var rune in clean.EnumerateRunes())
        {
            if (count == maximumLength) return (builder.ToString(), true);
            builder.Append(rune.ToString());
            count++;
        }
        return (builder.ToString(), false);
    }

    private WeeklyReviewBreakdown CreateBreakdown(Guid reviewId, WeeklyReviewBreakdownData item) =>
        new(
            reviewId,
            item.Dimension,
            item.Key,
            item.DisplayName,
            item.TradeCount,
            item.WinningTradeCount,
            item.LosingTradeCount,
            item.BreakevenTradeCount,
            item.NetProfitLoss,
            item.GrossProfit,
            item.GrossLoss,
            item.WinRate,
            item.ProfitFactor,
            item.Expectancy,
            item.AverageNetProfitLoss,
            item.AverageRMultiple,
            item.PlanAdherenceRate,
            clock.UtcNow);

    private WeeklyReviewFinding CreateFinding(Guid reviewId, DetectedWeeklyPattern pattern)
    {
        var finding = new WeeklyReviewFinding(
            reviewId,
            pattern.FindingType,
            pattern.Severity,
            FindingSource.StatisticsEngine,
            pattern.Title,
            pattern.Description,
            pattern.Recommendation,
            clock.UtcNow);
        foreach (var tradeId in pattern.SupportingTradeIds.Distinct().Order())
        {
            finding.AddTradeReference(new(finding.Id, tradeId));
        }

        return finding;
    }

    private static WeeklyReviewStatisticsData MapStatistics(WeeklyStatisticsResult value) =>
        new(
            value.TradeCount,
            value.WinningTradeCount,
            value.LosingTradeCount,
            value.BreakevenTradeCount,
            value.GrossProfit,
            value.GrossLoss,
            value.NetProfitLoss,
            value.WinRate,
            value.LossRate,
            value.BreakevenRate,
            value.AverageWinner,
            value.AverageLoser,
            value.PayoffRatio,
            value.ProfitFactor,
            value.Expectancy,
            value.AverageRMultiple,
            value.MedianRMultiple,
            value.BestRMultiple,
            value.WorstRMultiple,
            value.MaximumDrawdown,
            value.MaximumDrawdownPercent,
            value.AverageTradeDurationMinutes,
            value.MedianTradeDurationMinutes,
            value.PlanAdherenceRate,
            value.MaximumWinningStreak,
            value.MaximumLosingStreak,
            value.LargestWinner,
            value.LargestLoser);

    private static WeeklyReviewDetailsModel MapDetails(WeeklyReview review, TradingAccount? account = null) =>
        new(
            MapSummary(review, account),
            review.PeriodStartUtc,
            review.PeriodEndUtc,
            review.WinningTradeCount,
            review.LosingTradeCount,
            review.BreakevenTradeCount,
            review.GrossProfit,
            review.GrossLoss,
            review.LossRate,
            review.BreakevenRate,
            review.AverageWinner,
            review.AverageLoser,
            review.PayoffRatio,
            review.MedianRMultiple,
            review.BestRMultiple,
            review.WorstRMultiple,
            review.MaximumDrawdownPercent,
            review.AverageTradeDurationMinutes,
            review.MedianTradeDurationMinutes,
            review.MaximumWinningStreak,
            review.MaximumLosingStreak,
            review.LargestWinner,
            review.LargestLoser,
            review.InputHash,
            review.FailureReason,
            ParseWarnings(review.WarningsJson),
            review.Breakdowns.OrderBy(item => item.Dimension).ThenBy(item => item.Key).Select(Map).ToArray(),
            review.EquityPoints.OrderBy(item => item.Sequence).Select(Map).ToArray(),
            review.Findings.OrderBy(item => item.FindingType).ThenBy(item => item.Title).Select(Map).ToArray(),
            review.TradeSnapshots.OrderBy(item => item.ClosedAt).ThenBy(item => item.OpenedAt).ThenBy(item => item.TradeId).Select(Map).ToArray());

    private static WeeklyReviewSummaryModel MapSummary(WeeklyReview review, TradingAccount? account = null)
    {
        account ??= review.TradingAccount;
        return new(
            review.Id,
            review.TradingAccountId,
            account?.Name ?? string.Empty,
            account?.Currency ?? "USD",
            review.WeekStartDate,
            review.WeekEndDate,
            review.TimeZoneId,
            review.Status,
            review.TradeCount,
            review.NetProfitLoss,
            review.WinRate,
            review.ProfitFactor,
            review.Expectancy,
            review.AverageRMultiple,
            review.MaximumDrawdown,
            review.PlanAdherenceRate,
            review.PerformanceScore,
            review.CalculationVersion,
            review.StatisticsCompletedAt,
            review.IsStale,
            review.StaleSince,
            review.StaleReason);
    }

    private static WeeklyReviewTradeSnapshotModel Map(WeeklyReviewTradeSnapshot value) =>
        new(
            value.Id,
            value.TradeId,
            value.ClosedAt,
            value.Instrument,
            value.ContractSymbol,
            value.Direction,
            value.SetupName,
            value.Session,
            value.FollowedTradingPlan,
            value.NetProfitLoss,
            value.RMultiple,
            value.PrimaryEmotion,
            value.DurationMinutes,
            ParseStringArray(value.TagsJson),
            ParseStringArray(value.MistakesJson),
            value.Notes,
            value.NotesTruncated,
            value.JournalExcerpt,
            value.JournalExcerptTruncated,
            value.ClassificationNotes,
            value.ClassificationNotesTruncated,
            value.SetupDescription,
            value.SetupDescriptionTruncated);

    private static WeeklyReviewBreakdownModel Map(WeeklyReviewBreakdown value) =>
        new(
            value.Id,
            value.Dimension,
            value.Key,
            value.DisplayName,
            value.TradeCount,
            value.WinningTradeCount,
            value.LosingTradeCount,
            value.BreakevenTradeCount,
            value.NetProfitLoss,
            value.GrossProfit,
            value.GrossLoss,
            value.WinRate,
            value.ProfitFactor,
            value.Expectancy,
            value.AverageNetProfitLoss,
            value.AverageRMultiple,
            value.PlanAdherenceRate);

    private static WeeklyReviewEquityPointModel Map(WeeklyReviewEquityPoint value) =>
        new(
            value.Id,
            value.WeeklyReviewTradeSnapshotId,
            value.Sequence,
            value.Timestamp,
            value.TradeNetProfitLoss,
            value.CumulativeNetProfitLoss,
            value.RunningPeak,
            value.Drawdown,
            value.DrawdownPercent);

    private static WeeklyReviewFindingModel Map(WeeklyReviewFinding value) =>
        new(
            value.Id,
            value.FindingType,
            value.Severity,
            value.Source,
            value.Title,
            value.Description,
            value.Recommendation,
            value.TradeReferences.Select(reference => reference.TradeId).Order().ToArray());

    private static string[] ParseWarnings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return ["Stored calculation warnings could not be read."];
        }
    }

    private static string[] ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private Guid GetRequiredUserId() => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();
}
