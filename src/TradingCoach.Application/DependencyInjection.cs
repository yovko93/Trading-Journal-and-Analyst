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
        services.AddSingleton<TradeStatisticsCalculator>();
        services.AddSingleton<IWeeklyEquityCurveCalculator, WeeklyEquityCurveCalculator>();
        services.AddSingleton<IWeeklyStatisticsCalculator, WeeklyStatisticsCalculator>();
        services.AddSingleton<IWeeklyBreakdownGenerator, WeeklyBreakdownGenerator>();
        services.AddSingleton<IWeeklyPatternDetector, WeeklyPatternDetector>();
        services.AddSingleton<IWeeklyInputHasher, WeeklyInputHasher>();
        return services;
    }
}
