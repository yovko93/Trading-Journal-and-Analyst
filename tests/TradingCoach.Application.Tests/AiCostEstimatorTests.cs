using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class AiCostEstimatorTests
{
    [Fact]
    public void ConfiguredPricingUsesCachedAndUncachedRates()
    {
        var estimator = new AiCostEstimator(Settings(new AiModelPricing(2m, 0.5m, 10m)));

        var result = estimator.Estimate(new AiUsage(1_000_000, 500_000, 200_000, 50_000), "test-model");

        result!.Amount.Should().Be(6.7m);
        result.Currency.Should().Be("USD");
        result.PricingVersion.Should().Be("test-pricing-v1");
    }

    [Fact]
    public void MissingCachedPriceFallsBackToInputPrice()
    {
        var estimator = new AiCostEstimator(Settings(new AiModelPricing(2m, null, 10m)));

        estimator.Estimate(new AiUsage(1_000_000, 0, 500_000, 0), "test-model")!.Amount.Should().Be(2m);
    }

    [Theory]
    [InlineData("unknown-model")]
    [InlineData("")]
    public void UnknownModelReturnsNull(string model)
    {
        var estimator = new AiCostEstimator(Settings(new AiModelPricing(2m, 0.5m, 10m)));

        estimator.Estimate(new AiUsage(1, 1, 0, 0), model).Should().BeNull();
    }

    [Fact]
    public void IncompletePricingReturnsNull()
    {
        var estimator = new AiCostEstimator(Settings(new AiModelPricing(null, null, 10m)));

        estimator.Estimate(new AiUsage(1, 1, 0, 0), "test-model").Should().BeNull();
    }

    private static WeeklyReviewAiRuntimeSettings Settings(AiModelPricing pricing) => new(
        true, "OpenAI", "test-model", "medium", 1000, false,
        "weekly-review-v1", "weekly-review-output-v1", TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(2),
        3, 1, 1500, 2000, 1000, 1000, 500, 12000, "test-pricing-v1",
        new Dictionary<string, AiModelPricing> { ["test-model"] = pricing });
}
