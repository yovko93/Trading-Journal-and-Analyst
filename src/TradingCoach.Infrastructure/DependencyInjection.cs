using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Infrastructure.Persistence;
using TradingCoach.Infrastructure.Time;

namespace TradingCoach.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTradingCoachInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TradingCoach")
            ?? throw new InvalidOperationException(
                "Connection string 'TradingCoach' is required. Configure ConnectionStrings:TradingCoach.");

        services.AddSingleton<IClock, SystemClock>();
        services.AddDbContext<TradingCoachDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());
        services.AddScoped<ITradingCoachDbContext>(provider =>
            provider.GetRequiredService<TradingCoachDbContext>());

        return services;
    }
}
