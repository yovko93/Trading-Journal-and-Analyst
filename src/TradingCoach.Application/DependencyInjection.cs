using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Services;

namespace TradingCoach.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTradingCoachApplication(this IServiceCollection services)
    {
        services.AddScoped<ITradingAccountService, TradingAccountService>();
        services.AddScoped<ITradeService, TradeService>();
        return services;
    }
}
