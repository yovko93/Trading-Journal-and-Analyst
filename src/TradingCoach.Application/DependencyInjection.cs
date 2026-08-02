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
        services.AddSingleton<TradeStatisticsCalculator>();
        return services;
    }
}
