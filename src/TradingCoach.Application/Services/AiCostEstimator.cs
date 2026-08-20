using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public sealed class AiCostEstimator(WeeklyReviewAiRuntimeSettings settings) : IAiCostEstimator
{
    public AiCostEstimate? Estimate(AiUsage usage, string model)
    {
        if (!settings.Pricing.TryGetValue(model, out var pricing)
            || pricing.InputPerMillionUsd is null
            || pricing.OutputPerMillionUsd is null)
            return null;
        var cachedPrice = pricing.CachedInputPerMillionUsd ?? pricing.InputPerMillionUsd.Value;
        var uncached = Math.Max(0, usage.InputTokens - usage.CachedInputTokens);
        var amount = uncached * pricing.InputPerMillionUsd.Value / 1_000_000m
            + usage.CachedInputTokens * cachedPrice / 1_000_000m
            + usage.OutputTokens * pricing.OutputPerMillionUsd.Value / 1_000_000m;
        return new(decimal.Round(amount, 8, MidpointRounding.AwayFromZero), "USD", settings.PricingVersion);
    }
}
