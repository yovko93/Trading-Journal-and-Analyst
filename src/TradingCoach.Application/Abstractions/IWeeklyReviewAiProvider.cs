using TradingCoach.Application.Models;

namespace TradingCoach.Application.Abstractions;

public interface IWeeklyReviewAiProvider
{
    Task<WeeklyReviewAiProviderResult> AnalyzeAsync(
        WeeklyReviewAiProviderRequest request,
        CancellationToken cancellationToken);
}

public interface IWeeklyReviewAiPromptCatalog
{
    WeeklyReviewAiPromptAsset Resolve(string promptVersion, string outputSchemaVersion);
}

public interface IWeeklyReviewAiOutputValidator
{
    WeeklyReviewAiValidationResult Validate(
        WeeklyReviewAiOutput output,
        WeeklyReviewAiValidationContext context);
}

public interface IAiCostEstimator
{
    AiCostEstimate? Estimate(AiUsage usage, string model);
}
