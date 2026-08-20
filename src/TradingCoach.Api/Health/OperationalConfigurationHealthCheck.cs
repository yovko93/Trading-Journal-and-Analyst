using Microsoft.Extensions.Diagnostics.HealthChecks;
using TradingCoach.Application.Models;

namespace TradingCoach.Api.Health;

internal sealed class OperationalConfigurationHealthCheck(
    AutomationRuntimeSettings automation,
    WeeklyReviewAiRuntimeSettings ai) : IHealthCheck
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
        };
        return Task.FromResult(HealthCheckResult.Healthy(
            "Optional automation integrations are reported without making disabled features unhealthy.", data));
    }
}
