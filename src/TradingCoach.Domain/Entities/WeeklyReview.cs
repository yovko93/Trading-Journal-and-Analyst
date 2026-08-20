using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReview
{
    private readonly List<WeeklyReviewFinding> _findings = [];
    private readonly List<WeeklyReviewTradeSnapshot> _tradeSnapshots = [];
    private readonly List<WeeklyReviewBreakdown> _breakdowns = [];
    private readonly List<WeeklyReviewEquityPoint> _equityPoints = [];
    private readonly List<WeeklyReviewAiAnalysis> _aiAnalyses = [];

    private WeeklyReview()
    {
    }

    public WeeklyReview(
        Guid tradingAccountId,
        DateOnly weekStartDate,
        DateOnly weekEndDate,
        string timeZoneId,
        DateTimeOffset periodStartUtc,
        DateTimeOffset periodEndUtc,
        string calculationVersion,
        string inputHash,
        DateTimeOffset createdAt)
    {
        if (weekStartDate.DayOfWeek != DayOfWeek.Monday)
        {
            throw new DomainValidationException("WeekStartDate must be a Monday.");
        }

        if (weekEndDate != weekStartDate.AddDays(6))
        {
            throw new DomainValidationException("WeekEndDate must be the Sunday following WeekStartDate.");
        }

        var utcStart = Guard.Utc(periodStartUtc);
        var utcEnd = Guard.Utc(periodEndUtc);
        if (utcEnd <= utcStart)
        {
            throw new DomainValidationException("PeriodEndUtc must be later than PeriodStartUtc.");
        }

        Id = Guid.NewGuid();
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        WeekStartDate = weekStartDate;
        WeekEndDate = weekEndDate;
        TimeZoneId = Guard.Required(timeZoneId, nameof(timeZoneId));
        PeriodStartUtc = utcStart;
        PeriodEndUtc = utcEnd;
        Status = WeeklyReviewStatus.Pending;
        CalculationVersion = Guard.Required(calculationVersion, nameof(calculationVersion));
        InputHash = Guard.Required(inputHash, nameof(inputHash));
        CreatedAt = Guard.Utc(createdAt);
    }

    // Preserves the milestone-one construction surface for existing callers and migration tests.
    public WeeklyReview(
        Guid tradingAccountId,
        DateOnly weekStartDate,
        DateOnly weekEndDate,
        WeeklyReviewStatus status,
        int tradeCount,
        decimal netProfitLoss,
        DateTimeOffset createdAt)
    {
        if (weekEndDate < weekStartDate)
        {
            throw new DomainValidationException("WeekEndDate cannot precede WeekStartDate.");
        }

        Id = Guid.NewGuid();
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        WeekStartDate = weekStartDate;
        WeekEndDate = weekEndDate;
        TimeZoneId = "UTC";
        PeriodStartUtc = new DateTimeOffset(weekStartDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        PeriodEndUtc = new DateTimeOffset(weekEndDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        Status = Guard.Defined(status, nameof(status));
        CalculationVersion = "legacy";
        InputHash = "legacy";
        TradeCount = Guard.NonNegative(tradeCount, nameof(tradeCount));
        NetProfitLoss = netProfitLoss;
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public Guid TradingAccountId { get; private set; }

    public TradingAccount? TradingAccount { get; private set; }

    public DateOnly WeekStartDate { get; private set; }

    public DateOnly WeekEndDate { get; private set; }

    public string TimeZoneId { get; private set; } = string.Empty;

    public DateTimeOffset PeriodStartUtc { get; private set; }

    public DateTimeOffset PeriodEndUtc { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    public string CalculationVersion { get; private set; } = string.Empty;

    public string InputHash { get; private set; } = string.Empty;

    public int TradeCount { get; private set; }

    public int WinningTradeCount { get; private set; }

    public int LosingTradeCount { get; private set; }

    public int BreakevenTradeCount { get; private set; }

    public decimal GrossProfit { get; private set; }

    public decimal GrossLoss { get; private set; }

    public decimal NetProfitLoss { get; private set; }

    public decimal? WinRate { get; private set; }

    public decimal? LossRate { get; private set; }

    public decimal? BreakevenRate { get; private set; }

    public decimal? AverageWinner { get; private set; }

    public decimal? AverageLoser { get; private set; }

    public decimal? PayoffRatio { get; private set; }

    public decimal? ProfitFactor { get; private set; }

    public decimal? Expectancy { get; private set; }

    public decimal? AverageRMultiple { get; private set; }

    public decimal? MedianRMultiple { get; private set; }

    public decimal? BestRMultiple { get; private set; }

    public decimal? WorstRMultiple { get; private set; }

    public decimal? MaximumDrawdown { get; private set; }

    public decimal? MaximumDrawdownPercent { get; private set; }

    public decimal? AverageTradeDurationMinutes { get; private set; }

    public decimal? MedianTradeDurationMinutes { get; private set; }

    public decimal? PlanAdherenceRate { get; private set; }

    public int MaximumWinningStreak { get; private set; }

    public int MaximumLosingStreak { get; private set; }

    public decimal? LargestWinner { get; private set; }

    public decimal? LargestLoser { get; private set; }

    public int? PerformanceScore { get; private set; }

    public string? Summary { get; private set; }

    public string? StrongestSetup { get; private set; }

    public string? WeakestSetup { get; private set; }

    public string? RecommendedFocus { get; private set; }

    public string? RiskRecommendation { get; private set; }

    public string? RawAnalysisJson { get; private set; }

    public string? WarningsJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? StatisticsCompletedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? FailureReason { get; private set; }

    public bool IsStale { get; private set; }

    public DateTimeOffset? StaleSince { get; private set; }

    public string? StaleReason { get; private set; }

    public IReadOnlyCollection<WeeklyReviewFinding> Findings => _findings;

    public IReadOnlyCollection<WeeklyReviewTradeSnapshot> TradeSnapshots => _tradeSnapshots;

    public IReadOnlyCollection<WeeklyReviewBreakdown> Breakdowns => _breakdowns;

    public IReadOnlyCollection<WeeklyReviewEquityPoint> EquityPoints => _equityPoints;

    public IReadOnlyCollection<WeeklyReviewAiAnalysis> AiAnalyses => _aiAnalyses;

    public void StartStatistics(string calculationVersion, string inputHash)
    {
        CalculationVersion = Guard.Required(calculationVersion, nameof(calculationVersion));
        InputHash = Guard.Required(inputHash, nameof(inputHash));
        Status = WeeklyReviewStatus.CalculatingStatistics;
        FailureReason = null;
    }

    public void ReplaceCalculationChildren(
        IEnumerable<WeeklyReviewTradeSnapshot> tradeSnapshots,
        IEnumerable<WeeklyReviewBreakdown> breakdowns,
        IEnumerable<WeeklyReviewEquityPoint> equityPoints,
        IEnumerable<WeeklyReviewFinding> findings)
    {
        ClearCalculationChildren();
        _tradeSnapshots.AddRange(tradeSnapshots);
        _breakdowns.AddRange(breakdowns);
        _equityPoints.AddRange(equityPoints);
        _findings.AddRange(findings);
    }

    public void ClearCalculationChildren()
    {
        _equityPoints.Clear();
        _breakdowns.Clear();
        _tradeSnapshots.Clear();
        _findings.RemoveAll(finding => finding.Source == FindingSource.StatisticsEngine);
    }

    public void CompleteStatistics(
        WeeklyReviewStatisticsData statistics,
        string calculationVersion,
        string inputHash,
        string? warningsJson,
        DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(statistics);
        TradeCount = Guard.NonNegative(statistics.TradeCount, nameof(statistics.TradeCount));
        WinningTradeCount = Guard.NonNegative(statistics.WinningTradeCount, nameof(statistics.WinningTradeCount));
        LosingTradeCount = Guard.NonNegative(statistics.LosingTradeCount, nameof(statistics.LosingTradeCount));
        BreakevenTradeCount = Guard.NonNegative(statistics.BreakevenTradeCount, nameof(statistics.BreakevenTradeCount));
        GrossProfit = Round(statistics.GrossProfit, 2);
        GrossLoss = Round(statistics.GrossLoss, 2);
        NetProfitLoss = Round(statistics.NetProfitLoss, 2);
        WinRate = Round(statistics.WinRate, 6);
        LossRate = Round(statistics.LossRate, 6);
        BreakevenRate = Round(statistics.BreakevenRate, 6);
        AverageWinner = Round(statistics.AverageWinner, 2);
        AverageLoser = Round(statistics.AverageLoser, 2);
        PayoffRatio = Round(statistics.PayoffRatio, 6);
        ProfitFactor = Round(statistics.ProfitFactor, 6);
        Expectancy = Round(statistics.Expectancy, 2);
        AverageRMultiple = Round(statistics.AverageRMultiple, 6);
        MedianRMultiple = Round(statistics.MedianRMultiple, 6);
        BestRMultiple = Round(statistics.BestRMultiple, 6);
        WorstRMultiple = Round(statistics.WorstRMultiple, 6);
        MaximumDrawdown = Round(statistics.MaximumDrawdown, 2);
        MaximumDrawdownPercent = Round(statistics.MaximumDrawdownPercent, 6);
        AverageTradeDurationMinutes = Round(statistics.AverageTradeDurationMinutes, 4);
        MedianTradeDurationMinutes = Round(statistics.MedianTradeDurationMinutes, 4);
        PlanAdherenceRate = Round(statistics.PlanAdherenceRate, 6);
        MaximumWinningStreak = statistics.MaximumWinningStreak;
        MaximumLosingStreak = statistics.MaximumLosingStreak;
        LargestWinner = Round(statistics.LargestWinner, 2);
        LargestLoser = Round(statistics.LargestLoser, 2);
        CalculationVersion = Guard.Required(calculationVersion, nameof(calculationVersion));
        InputHash = Guard.Required(inputHash, nameof(inputHash));
        WarningsJson = Guard.Optional(warningsJson);
        Status = WeeklyReviewStatus.StatisticsCompleted;
        StatisticsCompletedAt = Guard.Utc(completedAt);
        FailureReason = null;
        IsStale = false;
        StaleSince = null;
        StaleReason = null;
    }

    public void MarkStale(string reason, DateTimeOffset staleSince)
    {
        if (Status is not (WeeklyReviewStatus.StatisticsCompleted or WeeklyReviewStatus.AwaitingAiAnalysis or WeeklyReviewStatus.Completed))
        {
            return;
        }

        IsStale = true;
        StaleSince ??= Guard.Utc(staleSince);
        StaleReason = Guard.Required(reason, nameof(reason));
    }

    public void MarkFailed(string safeFailureReason)
    {
        Status = WeeklyReviewStatus.Failed;
        FailureReason = Guard.Required(safeFailureReason, nameof(safeFailureReason));
    }

    public void SetPerformanceScore(int? performanceScore)
    {
        PerformanceScore = Guard.Score(performanceScore, 0, 100, nameof(performanceScore));
    }

    private static decimal Round(decimal value, int decimals) =>
        decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static decimal? Round(decimal? value, int decimals) =>
        value is null ? null : Round(value.Value, decimals);
}

public sealed record WeeklyReviewStatisticsData(
    int TradeCount,
    int WinningTradeCount,
    int LosingTradeCount,
    int BreakevenTradeCount,
    decimal GrossProfit,
    decimal GrossLoss,
    decimal NetProfitLoss,
    decimal? WinRate,
    decimal? LossRate,
    decimal? BreakevenRate,
    decimal? AverageWinner,
    decimal? AverageLoser,
    decimal? PayoffRatio,
    decimal? ProfitFactor,
    decimal? Expectancy,
    decimal? AverageRMultiple,
    decimal? MedianRMultiple,
    decimal? BestRMultiple,
    decimal? WorstRMultiple,
    decimal? MaximumDrawdown,
    decimal? MaximumDrawdownPercent,
    decimal? AverageTradeDurationMinutes,
    decimal? MedianTradeDurationMinutes,
    decimal? PlanAdherenceRate,
    int MaximumWinningStreak,
    int MaximumLosingStreak,
    decimal? LargestWinner,
    decimal? LargestLoser);
