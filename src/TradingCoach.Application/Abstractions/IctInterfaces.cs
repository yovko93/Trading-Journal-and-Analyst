using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface IIctDetector
{
    string AlgorithmCode { get; }
    string AlgorithmVersion { get; }
}

public interface IAtrCalculator : IIctDetector
{
    IReadOnlyList<decimal?> Calculate(IReadOnlyList<IctAnalysisBar> bars, int period);
}

public interface ISwingDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars, IctEngineConfiguration configuration);
}

public interface IReferenceLevelDetector : IIctDetector
{
    (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedSessionRange> Sessions,
        IReadOnlyList<IctDetectedWarning> Warnings) Detect(IReadOnlyList<IctAnalysisBar> bars,
        IctEngineConfiguration configuration);
}

public interface ILiquidityDetector : IIctDetector
{
    (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedLiquidityPool> Pools) Detect(
        IReadOnlyList<IctDetectedFeature> structuralAndReferenceFeatures, decimal tickSize,
        IctEngineConfiguration configuration);
}

public interface ILiquiditySweepDetector : IIctDetector
{
    (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedLiquidityPool> Pools) Detect(
        IReadOnlyList<IctAnalysisBar> bars, IReadOnlyList<IctDetectedLiquidityPool> pools,
        decimal tickSize, IctEngineConfiguration configuration);
}

public interface IDisplacementDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        decimal tickSize, IctEngineConfiguration configuration);
}

public interface IFairValueGapDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, decimal tickSize,
        IctEngineConfiguration configuration);
}

public interface IStructureDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> swings, IReadOnlyList<IctDetectedFeature> displacement,
        IReadOnlyList<IctDetectedFeature> sweeps, IctEngineConfiguration configuration);
}

public interface ICisdDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, IctEngineConfiguration configuration);
}

public interface IOrderBlockDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, IReadOnlyList<IctDetectedFeature> structureEvents,
        IctEngineConfiguration configuration);
}

public interface IBreakerDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> orderBlocks, IctEngineConfiguration configuration);
}

public interface IDealingRangeDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctDetectedFeature> swings,
        IReadOnlyList<IctDetectedFeature> structureEvents, IctEngineConfiguration configuration);
}

public interface IOteDetector : IIctDetector
{
    IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctDetectedFeature> dealingRanges,
        IctEngineConfiguration configuration);
}

public interface ISmtDetector : IIctDetector
{
    (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedWarning> Warnings) Detect(
        IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> bars,
        IReadOnlyDictionary<string, IReadOnlyList<IctDetectedFeature>> swings,
        IctEngineConfiguration configuration);
}

public interface IIctModelMatcher
{
    IReadOnlyCollection<IctModelMatch> Match(IReadOnlyCollection<IctDetectedFeature> features,
        IctDirection direction, DateTimeOffset at);
    IReadOnlyList<IctModelDefinition> GetDefinitions();
}

public interface IIctScenarioEngine : IIctDetector
{
    IReadOnlyList<IctDetectedScenario> Evaluate(string rootSymbol,
        IReadOnlyList<IctAnalysisBar> bars, IReadOnlyList<IctDetectedFeature> features,
        IctEngineConfiguration configuration);
}

public interface IIctScenarioOutcomeEvaluator
{
    IReadOnlyList<IctDetectedScenarioOutcome> Evaluate(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedScenario> scenarios, int expiryBars);
}

public interface IIctDetectionPipeline
{
    IctDetectionResult Analyze(IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> barsByRoot,
        string requestedRoot, IReadOnlyDictionary<string, decimal> tickSizes,
        IctEngineConfiguration configuration);
}

public interface IIctInputHasher
{
    (string MarketDataHash, string AnalysisHash) Hash(
        IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> barsByRoot,
        IctAnalysisRequest request, IctEngineConfiguration configuration);
}

public interface IIctAnalysisService
{
    Task<IctAnalysisRunModel> QueueAsync(IctAnalysisRequest request, CancellationToken cancellationToken);
    Task<IctAnalysisRunModel?> GetAsync(Guid analysisId, CancellationToken cancellationToken);
    Task ExecuteAsync(Guid analysisId, CancellationToken cancellationToken);
    Task<IctPagedResult<IctFeatureModel>> GetFeaturesAsync(Guid analysisId, IctFeatureType? featureType,
        IctDirection? direction, MarketTimeframe? timeframe, DateTimeOffset? from,
        DateTimeOffset? toInclusive, IctFeatureState? state, int page, int pageSize, CancellationToken cancellationToken);
    Task<IctFeatureModel?> GetFeatureAsync(Guid featureId, CancellationToken cancellationToken);
    Task<IctPagedResult<IctScenarioModel>> GetScenariosAsync(Guid analysisId, DateTimeOffset? from,
        DateTimeOffset? toInclusive, IctDirection? direction, IctScenarioState? state, int? minimumScore,
        string? modelCode, string? sessionCode, DayOfWeek? weekday, bool? htfAligned,
        bool? smtPresent, bool? fvgPresent, int page, int pageSize, CancellationToken cancellationToken);
    Task<IctScenarioPerformanceModel?> GetPerformanceAsync(Guid analysisId, CancellationToken cancellationToken);
    Task<IctMarketContext?> GetContextAsync(string symbol, DateTimeOffset timestamp, CancellationToken cancellationToken);
}

public interface IIctAnalysisBarLoader
{
    Task<IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>>> LoadBarsAsync(
        IctAnalysisRequest request, CancellationToken cancellationToken);
}

public interface IIctAnalysisJobProcessor
{
    Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken);
}

public interface IIctReplayAnalysisEngine
{
    Task<IctReplayResult> RunAsync(IctReplayAnalysisRequest request, CancellationToken cancellationToken);
}

public interface IIctAnalysisStalenessService
{
    Task MarkOverlappingRunsStaleAsync(MarketBar revisedBar, DateTimeOffset now,
        CancellationToken cancellationToken);
}
