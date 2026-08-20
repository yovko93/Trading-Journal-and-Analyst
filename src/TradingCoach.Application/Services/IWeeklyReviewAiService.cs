using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public interface IWeeklyReviewAiInputService
{
    Task<WeeklyReviewAiInputPreview?> PreviewAsync(
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyReviewAiPrivacyOptions privacyOptions,
        CancellationToken cancellationToken);

    Task<WeeklyReviewAiInputPreview?> PreviewForUserAsync(
        Guid userId,
        Guid tradingAccountId,
        Guid weeklyReviewId,
        WeeklyReviewAiPrivacyOptions privacyOptions,
        CancellationToken cancellationToken);
}

public interface IWeeklyReviewAiService
{
    Task<WeeklyReviewAiInputPreview?> PreviewAsync(Guid accountId, Guid reviewId,
        WeeklyReviewAiPrivacyOptions options, CancellationToken cancellationToken);
    Task<QueueWeeklyReviewAiAnalysisResult> QueueAsync(QueueWeeklyReviewAiAnalysisCommand command,
        CancellationToken cancellationToken);
    Task<QueueWeeklyReviewAiAnalysisResult> QueueForUserAsync(Guid userId,
        QueueWeeklyReviewAiAnalysisCommand command, CancellationToken cancellationToken);
    Task<PagedResult<WeeklyReviewAiAnalysisSummaryModel>?> ListAsync(Guid accountId, Guid reviewId,
        int page, int pageSize, CancellationToken cancellationToken);
    Task<WeeklyReviewAiAnalysisDetailsModel?> GetAsync(Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken);
    Task<WeeklyReviewAiStatusModel?> GetStatusAsync(Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken);
    Task<WeeklyReviewAiAnalysisSummaryModel?> RetryAsync(Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken);
    Task<WeeklyReviewAiAnalysisSummaryModel?> CancelAsync(Guid accountId, Guid reviewId, Guid analysisId,
        CancellationToken cancellationToken);
}

public interface IWeeklyReviewAiJobProcessor
{
    Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken);
}
