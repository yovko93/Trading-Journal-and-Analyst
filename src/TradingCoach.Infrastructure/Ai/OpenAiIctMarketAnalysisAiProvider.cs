using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Ai;

internal sealed class OpenAiIctMarketAnalysisAiProvider(IWeeklyReviewAiProvider sharedProvider)
    : IIctMarketAnalysisAiProvider
{
    public async Task<IctMarketAnalysisAiProviderResult> AnalyzeAsync(
        IctMarketAnalysisAiProviderRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await sharedProvider.AnalyzeAsync(new(request.SystemPrompt, request.Instructions,
                request.StructuredInputJson, request.OutputSchemaJson, request.PromptVersion,
                request.OutputSchemaVersion, request.Model, request.ReasoningEffort,
                request.MaximumOutputTokens, request.ClientRequestId, request.IsSemanticRepair,
                request.SemanticValidationErrors)
            {
                InputEnvelopeName = "ICT_MARKET_ANALYSIS",
                OutputFormatName = "ict_market_analysis_output",
                OutputDescription = "Evidence-grounded historical ICT market interpretation",
            }, cancellationToken);
            return new(result.Provider, result.ProviderResponseId, result.ProviderRequestId,
                result.Model, result.CompletionStatus, result.StructuredOutputJson, result.Usage,
                result.ProcessingMetadata);
        }
        catch (WeeklyReviewAiProviderException exception)
        {
            throw new IctMarketAiProviderException(exception.Category, exception.ErrorCode,
                exception.Message, exception.IsTransient, exception.ProviderRequestId, exception);
        }
    }
}
