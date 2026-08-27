using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Services;

namespace TradingCoach.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTradingCoachApplication(this IServiceCollection services)
    {
        services.AddScoped<ITradingAccountService, TradingAccountService>();
        services.AddScoped<ITradeService, TradeService>();
        services.AddScoped<ITradeImportService, TradeImportService>();
        services.AddScoped<IExecutionGroupingService, ExecutionGroupingService>();
        services.AddScoped<IWeeklyReviewService, WeeklyReviewService>();
        services.AddScoped<IWeeklyReviewAiInputBuilder, WeeklyReviewAiInputBuilder>();
        services.AddScoped<IWeeklyReviewAiInputService, WeeklyReviewAiInputService>();
        services.AddScoped<IWeeklyReviewAiService, WeeklyReviewAiService>();
        services.AddScoped<IWeeklyReviewAiJobProcessor, WeeklyReviewAiJobProcessor>();
        services.AddScoped<IWeeklyAutomationService, WeeklyAutomationService>();
        services.AddScoped<IWeeklyAutomationScheduler, WeeklyAutomationScheduler>();
        services.AddScoped<IScheduledJobProcessor, ScheduledJobProcessor>();
        services.AddScoped<IWeeklyAutomationCompletionService, WeeklyAutomationCompletionService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationOrchestrator, NotificationOrchestrator>();
        services.AddScoped<INotificationDeliveryService, NotificationDeliveryService>();
        services.AddScoped<IAiOperationsTelemetryService, AiOperationsTelemetryService>();
        services.AddScoped<ITradeClassificationService, TradeClassificationService>();
        services.AddScoped<ITradeCorrectionService, TradeCorrectionService>();
        services.AddScoped<IWeeklyReviewStalenessService, WeeklyReviewStalenessService>();
        services.AddScoped<ITradeAuditService, TradeAuditService>();
        services.AddScoped<ITradeTaxonomyService, TradeTaxonomyService>();
        services.AddSingleton<TradeStatisticsCalculator>();
        services.AddSingleton<IWeeklyEquityCurveCalculator, WeeklyEquityCurveCalculator>();
        services.AddSingleton<IWeeklyStatisticsCalculator, WeeklyStatisticsCalculator>();
        services.AddSingleton<IWeeklyBreakdownGenerator, WeeklyBreakdownGenerator>();
        services.AddSingleton<IWeeklyPatternDetector, WeeklyPatternDetector>();
        services.AddSingleton<IWeeklyInputHasher, WeeklyInputHasher>();
        services.AddSingleton<IWeeklyReviewAiOutputValidator, WeeklyReviewAiOutputValidator>();
        services.AddSingleton<IAiCostEstimator, AiCostEstimator>();
        services.AddSingleton<IWeeklyScheduleCalculator, WeeklyScheduleCalculator>();
        services.AddSingleton<ICmeFuturesSymbolParser, CmeFuturesSymbolParser>();
        services.AddSingleton<IMarketBarAggregator, MarketBarAggregator>();
        services.AddSingleton<IMarketBarValidator, MarketBarValidator>();
        services.AddSingleton<ITradingDayResolver, TradingDayResolver>();
        services.AddSingleton<IMarketDataGapDetector, MarketDataGapDetector>();
        services.AddSingleton<IReplayDelay, SystemReplayDelay>();
        services.AddScoped<IMarketInstrumentCatalogService, MarketInstrumentCatalogService>();
        services.AddScoped<IMarketDataBackfillService, MarketDataBackfillService>();
        services.AddScoped<IMarketDataJobService, MarketDataJobService>();
        services.AddScoped<IMarketDataJobProcessor, MarketDataJobProcessor>();
        services.AddScoped<IMarketBarQueryService, MarketBarQueryService>();
        services.AddScoped<IMarketReplayService, MarketReplayService>();
        services.AddScoped<ILiveMarketDataProvider, ReplayLiveMarketDataProvider>();
        services.AddScoped<IMarketDataCatalogQueryService, MarketDataCatalogQueryService>();
        services.AddScoped<ISyntheticMarketDataFixtureService, SyntheticMarketDataFixtureService>();
        services.AddSingleton<IAtrCalculator, WilderAtrCalculator>();
        services.AddSingleton<ISwingDetector, SwingDetector>();
        services.AddSingleton<IReferenceLevelDetector, ReferenceLevelDetector>();
        services.AddSingleton<ILiquidityDetector, LiquidityDetector>();
        services.AddSingleton<ILiquiditySweepDetector, LiquiditySweepDetector>();
        services.AddSingleton<IDisplacementDetector, DisplacementDetector>();
        services.AddSingleton<IFairValueGapDetector, FairValueGapDetector>();
        services.AddSingleton<IStructureDetector, StructureDetector>();
        services.AddSingleton<ICisdDetector, CisdDetector>();
        services.AddSingleton<IOrderBlockDetector, OrderBlockDetector>();
        services.AddSingleton<IBreakerDetector, BreakerDetector>();
        services.AddSingleton<IDealingRangeDetector, DealingRangeDetector>();
        services.AddSingleton<IOteDetector, OteDetector>();
        services.AddSingleton<ISmtDetector, SmtDetector>();
        services.AddSingleton<IIctModelMatcher, IctModelMatcher>();
        services.AddSingleton<IIctScenarioEngine, IctScenarioEngine>();
        services.AddSingleton<IIctScenarioOutcomeEvaluator, IctScenarioOutcomeEvaluator>();
        services.AddSingleton<IIctDetectionPipeline, IctDetectionPipeline>();
        services.AddSingleton<IIctInputHasher, IctInputHasher>();
        services.AddScoped<IctAnalysisService>();
        services.AddScoped<IIctAnalysisService>(provider => provider.GetRequiredService<IctAnalysisService>());
        services.AddScoped<IIctAnalysisBarLoader>(provider => provider.GetRequiredService<IctAnalysisService>());
        services.AddScoped<IIctAnalysisJobProcessor, IctAnalysisJobProcessor>();
        services.AddScoped<IIctAnalysisStalenessService, IctAnalysisStalenessService>();
        services.AddScoped<IIctReplayAnalysisEngine, IctReplayAnalysisEngine>();
        services.AddScoped<IIctMarketAiInputService, IctMarketAiInputService>();
        services.AddScoped<IIctMarketAiService, IctMarketAiService>();
        services.AddScoped<IIctMarketAiJobProcessor, IctMarketAiJobProcessor>();
        services.AddSingleton<IIctMarketAiOutputValidator, IctMarketAiOutputValidator>();
        return services;
    }
}
