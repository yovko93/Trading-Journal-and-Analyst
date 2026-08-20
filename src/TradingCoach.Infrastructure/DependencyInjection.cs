using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Infrastructure.Persistence;
using TradingCoach.Infrastructure.Importing;
using TradingCoach.Infrastructure.Time;
using TradingCoach.Infrastructure.Ai;
using TradingCoach.Infrastructure.Notifications;
using TradingCoach.Application.Services;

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
        services.AddSingleton<IInstrumentNormalizer, FuturesInstrumentNormalizer>();
        services.AddSingleton<IFuturesContractSpecificationProvider, FuturesContractSpecificationProvider>();
        services.AddSingleton<IBrokerTradeFileParser, TradovateCsvTradeFileParser>();
        services.AddSingleton<IBrokerTradeFileParser, TopstepCsvTradeFileParser>();
        services.AddDbContext<TradingCoachDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());
        services.AddScoped<ITradingCoachDbContext>(provider =>
            provider.GetRequiredService<TradingCoachDbContext>());
        var aiSettings = WeeklyReviewAiSettingsFactory.Create(configuration);
        services.AddSingleton(aiSettings);
        services.AddSingleton<IWeeklyReviewAiPromptCatalog>(
            new WeeklyReviewAiPromptCatalog(aiSettings.PromptVersion, aiSettings.OutputSchemaVersion));
        services.AddSingleton<IWeeklyReviewAiProvider, OpenAiWeeklyReviewAiProvider>();
        services.AddSingleton(AutomationSettingsFactory.Create(configuration));
        services.AddSingleton<IEmailNotificationProvider, LoggingEmailNotificationProvider>();

        return services;
    }
}
