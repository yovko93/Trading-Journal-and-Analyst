using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyReviewAiInputBuilder(IWeeklyReviewService weeklyReviewService)
    : IWeeklyReviewAiInputBuilder
{
    public async Task<WeeklyReviewAiInput?> BuildAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await weeklyReviewService.GetAsync(
            tradingAccountId,
            weeklyReviewId,
            cancellationToken);
        if (review is null)
        {
            return null;
        }

        return Map(review);
    }

    public async Task<WeeklyReviewAiInput?> BuildForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken)
    {
        var review = await weeklyReviewService.GetForUserAsync(
            userId, tradingAccountId, weeklyReviewId, cancellationToken);
        return review is null ? null : Map(review);
    }

    private static WeeklyReviewAiInput Map(WeeklyReviewDetailsModel review) => new(
            review.Summary.TradingAccountId,
            review.Summary.AccountName,
            review.Summary.Currency,
            review.Summary.WeekStartDate,
            review.Summary.WeekEndDate,
            review.Summary.TimeZoneId,
            review.PeriodStartUtc,
            review.PeriodEndUtc,
            review.Summary,
            review.Breakdowns,
            review.Trades,
            review.Findings.Where(finding => finding.Source == FindingSource.StatisticsEngine).ToArray(),
            review.Summary.CalculationVersion,
            review.InputHash);
}
