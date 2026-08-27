using TradingCoach.Application.Models;

namespace TradingCoach.Application.Abstractions;

public interface IIctMarketAnalysisAiProvider
{
    Task<IctMarketAnalysisAiProviderResult> AnalyzeAsync(IctMarketAnalysisAiProviderRequest request,
        CancellationToken cancellationToken);
}

public interface IIctMarketAiPromptCatalog
{
    IctMarketAiPromptAsset Resolve(string promptVersion, string outputSchemaVersion);
}

public interface IIctMarketAiOutputValidator
{
    IctMarketAiValidationResult Validate(IctMarketAiOutput output, IctMarketAiValidationContext context);
}
