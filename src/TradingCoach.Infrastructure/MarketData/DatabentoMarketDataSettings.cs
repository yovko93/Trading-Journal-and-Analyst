using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.MarketData;

public sealed class DatabentoMarketDataSettings
{
    public bool Enabled { get; init; }
    public string ApiKey { get; init; } = string.Empty;
    public string Dataset { get; init; } = "GLBX.MDP3";
    public Uri BaseUrl { get; init; } = new("https://hist.databento.com");
    public int MaximumRetries { get; init; } = 3;
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(60);
}

internal static class DatabentoMarketDataSettingsFactory
{
    public static (MarketDataRuntimeSettings Runtime, DatabentoMarketDataSettings Provider) Create(
        IConfiguration configuration)
    {
        var section = configuration.GetSection("MarketData");
        var provider = section.GetSection("Databento");
        var timeout = TimeSpan.FromSeconds(Bounded(provider.GetValue("RequestTimeoutSeconds", 60), 5, 600));
        var runtime = new MarketDataRuntimeSettings
        {
            Enabled = provider.GetValue("Enabled", false),
            ProviderName = section.GetValue("Provider", "Databento")!,
            Dataset = provider.GetValue("Dataset", "GLBX.MDP3")!,
            MaximumBackfillDaysPerRequest = Bounded(section.GetValue("MaximumBackfillDaysPerRequest", 31), 1, 366),
            MaximumBarsPerRequest = Bounded(section.GetValue("MaximumBarsPerRequest", 100_000), 100, 1_000_000),
            MaximumReturnedBars = Bounded(section.GetValue("MaximumReturnedBars", 5_000), 100, 100_000),
            MaximumConcurrentProviderRequests = Bounded(section.GetValue("MaximumConcurrentProviderRequests", 2), 1, 16),
            ProviderRequestTimeout = timeout,
            JobPollInterval = TimeSpan.FromSeconds(Bounded(section.GetValue("JobPollIntervalSeconds", 5), 1, 300)),
            JobLeaseDuration = TimeSpan.FromSeconds(Bounded(section.GetValue("JobLeaseDurationSeconds", 300), 30, 3600)),
            MaxJobAttempts = Bounded(section.GetValue("MaxJobAttempts", 3), 1, 20),
            SyntheticFixtureEnabled = section.GetValue("SyntheticFixtureEnabled", false),
            OneMinuteRetentionDays = section.GetSection("Retention").GetValue<int?>("OneMinuteDays"),
        };
        var settings = new DatabentoMarketDataSettings
        {
            Enabled = runtime.Enabled,
            ApiKey = provider["ApiKey"] ?? configuration["DATABENTO_API_KEY"] ?? string.Empty,
            Dataset = runtime.Dataset,
            BaseUrl = new Uri(provider.GetValue("BaseUrl", "https://hist.databento.com")!, UriKind.Absolute),
            MaximumRetries = Bounded(provider.GetValue("MaximumRetries", 3), 1, 8),
            RequestTimeout = timeout,
        };
        return (runtime, settings);
    }

    private static int Bounded(int value, int minimum, int maximum) => Math.Clamp(value, minimum, maximum);
}
