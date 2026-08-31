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
using TradingCoach.Infrastructure.MarketData;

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
        services.AddDbContextFactory<TradingCoachDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());
        services.AddScoped<ITradingCoachDbContext>(provider =>
            provider.GetRequiredService<TradingCoachDbContext>());
        services.AddScoped<ILiveMarketDataStore, LiveMarketDataStore>();
        var aiSettings = WeeklyReviewAiSettingsFactory.Create(configuration);
        services.AddSingleton(aiSettings);
        services.AddSingleton<IWeeklyReviewAiPromptCatalog>(
            new WeeklyReviewAiPromptCatalog(aiSettings.PromptVersion, aiSettings.OutputSchemaVersion));
        services.AddSingleton<IWeeklyReviewAiProvider, OpenAiWeeklyReviewAiProvider>();
        var marketAiSettings = IctMarketAiSettingsFactory.Create(configuration);
        services.AddSingleton(marketAiSettings);
        services.AddSingleton<IIctMarketAiPromptCatalog>(
            new IctMarketAiPromptCatalog(marketAiSettings.PromptVersion,
                marketAiSettings.OutputSchemaVersion));
        services.AddSingleton<IIctMarketAnalysisAiProvider, OpenAiIctMarketAnalysisAiProvider>();
        services.AddSingleton(AutomationSettingsFactory.Create(configuration));
        services.AddSingleton<IEmailNotificationProvider, LoggingEmailNotificationProvider>();
        var marketData = DatabentoMarketDataSettingsFactory.Create(configuration);
        services.AddSingleton(marketData.Runtime);
        services.AddSingleton(marketData.Provider);
        services.AddHttpClient("DatabentoHistorical", client => client.BaseAddress = marketData.Provider.BaseUrl);
        services.AddSingleton<IHistoricalMarketDataProvider, DatabentoHistoricalMarketDataProvider>();
        var liveMarketData = DatabentoLiveSettingsFactory.Create(configuration);
        services.AddSingleton(liveMarketData.Runtime);
        services.AddSingleton(liveMarketData.Provider);
        services.AddSingleton<IDatabentoRawAuthenticator, DatabentoRawAuthenticator>();
        services.AddSingleton<ILiveRawMarketDataClient, DatabentoRawLiveClient>();
        services.AddSingleton(IctEngineSettingsFactory.Create(configuration));

        return services;
    }
}
