using TradingCoach.Application.Abstractions;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewStalenessService(ITradingCoachDbContext dbContext, IClock clock)
    : IWeeklyReviewStalenessService
{
    public async Task<int> MarkAffectedReviewsStaleAsync(Guid tradeId, Guid tradingAccountId, DateTimeOffset? closedAt,
        string reason, CancellationToken cancellationToken)
    {
        if (closedAt is null) return 0;
        var reviews = await dbContext.ListCalculatedReviewsContainingTradeAsync(
            tradeId, tradingAccountId, closedAt.Value, cancellationToken);
        foreach (var review in reviews) review.MarkStale(reason, clock.UtcNow);
        return reviews.Count;
    }
}
