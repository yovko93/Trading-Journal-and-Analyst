using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Ai;

internal static class IctMarketAiSettingsFactory
{
    public static IctMarketAiRuntimeSettings Create(IConfiguration configuration)
    {
        var feature = configuration.GetSection("MarketAnalysis:Ai");
        var provider = configuration.GetSection("OpenAI:MarketAnalysis");
        return new(
            feature.GetValue("Enabled", false),
            feature.GetValue("MarketDataAiUseApproved", false),
            "OpenAI",
            provider["Model"] ?? configuration["OpenAI:WeeklyReview:Model"] ?? "gpt-5.6-terra",
            provider["ReasoningEffort"] ?? "medium",
            Math.Clamp(provider.GetValue("MaxOutputTokens", 6000), 256, 20_000),
            Store: false,
            provider["PromptVersion"] ?? "ict-market-analysis-v1",
            provider["OutputSchemaVersion"] ?? "ict-market-analysis-output-v1",
            TimeSpan.FromSeconds(Math.Clamp(provider.GetValue("PollIntervalSeconds", 5), 1, 300)),
            TimeSpan.FromSeconds(Math.Clamp(provider.GetValue("LeaseDurationSeconds", 120), 30, 1800)),
            Math.Clamp(provider.GetValue("MaxJobAttempts", 3), 1, 10),
            Math.Clamp(provider.GetValue("MaxSemanticRepairAttempts", 1), 0, 1),
            Math.Clamp(feature.GetValue("MaximumFeaturesPerInstrument", 120), 20, 300),
            Math.Clamp(feature.GetValue("MaximumScenariosPerInstrument", 20), 1, 50));
    }
}
