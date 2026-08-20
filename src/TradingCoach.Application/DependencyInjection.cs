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
        return services;
    }
}
