using Microsoft.Extensions.Diagnostics.HealthChecks;
using TradingCoach.Application.Models;

namespace TradingCoach.Api.Health;

internal sealed class OperationalConfigurationHealthCheck(
    AutomationRuntimeSettings automation,
    WeeklyReviewAiRuntimeSettings ai,
    MarketDataRuntimeSettings marketData,
    LiveMarketDataRuntimeSettings liveMarketData) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["scheduler"] = automation.Enabled ? "enabled" : "disabled",
            ["aiProvider"] = ai.Enabled ? "enabled" : "disabled",
            ["emailProvider"] = automation.EmailEnabled ? "enabled" : "disabled",
            ["emailProviderType"] = automation.EmailProvider,
            ["pricingCatalog"] = ai.PricingVersion,
            ["marketDataProvider"] = marketData.ProviderName,
            ["marketData"] = marketData.Enabled ? "enabled" : "disabled",
            ["marketDataDataset"] = marketData.Dataset,
            ["liveMarketData"] = liveMarketData.Enabled ? "enabled" : "disabled",
            ["liveMarketDataProvider"] = liveMarketData.Provider,
            ["liveMarketDataDataset"] = liveMarketData.Dataset,
        };
        return Task.FromResult(HealthCheckResult.Healthy(
            "Optional automation and market-data integrations are reported without making disabled features unhealthy.", data));
    }
}
