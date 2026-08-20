using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public interface IWeeklyReviewService
{
    Task<WeeklyReviewGenerationResult> GenerateAsync(
        GenerateWeeklyReviewCommand command,
        CancellationToken cancellationToken);

    Task<WeeklyReviewGenerationResult> GenerateForUserAsync(
        Guid userId,
        GenerateWeeklyReviewCommand command,
        CancellationToken cancellationToken);

    Task<WeeklyReviewDetailsModel?> GetAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);

    Task<WeeklyReviewDetailsModel?> GetForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);

    Task<PagedResult<WeeklyReviewSummaryModel>> GetForAccountAsync(
        WeeklyReviewQuery query,
        CancellationToken cancellationToken);

    Task<PagedResult<WeeklyReviewTradeSnapshotModel>?> GetTradesAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WeeklyReviewBreakdownModel>?> GetBreakdownsAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyBreakdownDimension? dimension,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WeeklyReviewEquityPointModel>?> GetEquityCurveAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WeeklyReviewFindingModel>?> GetFindingsAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);
}

public interface IWeeklyReviewAiInputBuilder
{
    Task<WeeklyReviewAiInput?> BuildAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);

    Task<WeeklyReviewAiInput?> BuildForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        CancellationToken cancellationToken);
}
