using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReview
{
    private readonly List<WeeklyReviewFinding> _findings = [];

    private WeeklyReview()
    {
    }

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
        Status = Guard.Defined(status, nameof(status));
        TradeCount = Guard.NonNegative(tradeCount, nameof(tradeCount));
        NetProfitLoss = netProfitLoss;
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public Guid TradingAccountId { get; private set; }

    public TradingAccount? TradingAccount { get; private set; }

    public DateOnly WeekStartDate { get; private set; }

    public DateOnly WeekEndDate { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    public int TradeCount { get; private set; }

    public decimal NetProfitLoss { get; private set; }

    public decimal? WinRate { get; private set; }

    public decimal? ProfitFactor { get; private set; }

    public decimal? Expectancy { get; private set; }

    public decimal? AverageRMultiple { get; private set; }

    public decimal? MaximumDrawdown { get; private set; }

    public int? PerformanceScore { get; private set; }

    public string? Summary { get; private set; }

    public string? StrongestSetup { get; private set; }

    public string? WeakestSetup { get; private set; }

    public string? RecommendedFocus { get; private set; }

    public string? RiskRecommendation { get; private set; }

    public string? RawAnalysisJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public IReadOnlyCollection<WeeklyReviewFinding> Findings => _findings;

    public void SetPerformanceScore(int? performanceScore)
    {
        PerformanceScore = Guard.Score(performanceScore, 0, 100, nameof(performanceScore));
    }
}
