using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public interface IIctMarketAiInputService
{
    Task<IctMarketAiInputPreview> PreviewAsync(DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken);
    Task<IctMarketAiInputPreview> PreviewForUserAsync(Guid userId, DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken);
}

public interface IIctMarketAiService
{
    Task<IctMarketAiInputPreview> PreviewAsync(DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken);
    Task<QueueIctMarketAiAnalysisResult> QueueAsync(QueueIctMarketAiAnalysisCommand command,
        CancellationToken cancellationToken);
    Task<PagedResult<IctMarketAiAnalysisSummaryModel>> ListAsync(DateTimeOffset? fromInclusive,
        DateTimeOffset? toInclusive, IctMarketAiAnalysisStatus? status, WeeklyReviewAiOutputLanguage? language,
        int page, int pageSize, CancellationToken cancellationToken);
    Task<IctMarketAiAnalysisDetailsModel?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IctMarketAiStatusModel?> GetStatusAsync(Guid id, CancellationToken cancellationToken);
    Task<IctMarketAiAnalysisSummaryModel?> RetryAsync(Guid id, CancellationToken cancellationToken);
    Task<IctMarketAiAnalysisSummaryModel?> CancelAsync(Guid id, CancellationToken cancellationToken);
    Task<IctMarketAiEvidenceModel?> GetEvidenceAsync(Guid id, CancellationToken cancellationToken);
}

public interface IIctMarketAiJobProcessor
{
    Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken);
}
