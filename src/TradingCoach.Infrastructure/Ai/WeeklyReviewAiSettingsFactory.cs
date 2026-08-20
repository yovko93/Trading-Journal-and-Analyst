using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Ai;

internal static class WeeklyReviewAiSettingsFactory
{
    public static WeeklyReviewAiRuntimeSettings Create(IConfiguration configuration)
    {
        var weekly = configuration.GetSection("OpenAI:WeeklyReview");
        var pricing = new Dictionary<string, AiModelPricing>(StringComparer.Ordinal);
        AddPricing(configuration.GetSection("OpenAI:Pricing"), pricing);
        AddPricing(configuration.GetSection("AiPricing:Models"), pricing);

        static void AddPricing(IConfigurationSection section, IDictionary<string, AiModelPricing> destination)
        {
            foreach (var model in section.GetChildren())
            {
                _ = DateOnly.TryParse(model["EffectiveFrom"], out var effectiveFrom);
                destination[model.Key] = new(
                    model.GetValue<decimal?>("InputPerMillionUsd"),
                    model.GetValue<decimal?>("CachedInputPerMillionUsd"),
                    model.GetValue<decimal?>("OutputPerMillionUsd"),
                    effectiveFrom == default ? null : effectiveFrom);
            }
        }

        var maxOutput = Math.Clamp(weekly.GetValue("MaxOutputTokens", 5000), 256, 20_000);
        var repairAttempts = Math.Clamp(weekly.GetValue("MaxSemanticRepairAttempts", 1), 0, 1);
        return new(
            configuration.GetValue("OpenAI:Enabled", false),
            "OpenAI",
            weekly["Model"] ?? "gpt-5.6-terra",
            weekly["ReasoningEffort"] ?? "medium",
            maxOutput,
            Store: false,
            weekly["PromptVersion"] ?? "weekly-review-v1",
            weekly["OutputSchemaVersion"] ?? "weekly-review-output-v1",
            TimeSpan.FromSeconds(Math.Clamp(weekly.GetValue("PollIntervalSeconds", 5), 1, 300)),
            TimeSpan.FromSeconds(Math.Clamp(weekly.GetValue("LeaseDurationSeconds", 120), 30, 1800)),
            Math.Clamp(weekly.GetValue("MaxJobAttempts", 3), 1, 10),
            repairAttempts,
            Math.Clamp(weekly.GetValue("TradeNotesMaximumCharacters", 1500), 100, 5000),
            Math.Clamp(weekly.GetValue("JournalExcerptMaximumCharacters", 2000), 100, 5000),
            Math.Clamp(weekly.GetValue("ClassificationNotesMaximumCharacters", 1000), 100, 5000),
            Math.Clamp(weekly.GetValue("SetupDescriptionMaximumCharacters", 1000), 100, 5000),
            Math.Clamp(weekly.GetValue("MistakeNotesMaximumCharacters", 500), 50, 2000),
            Math.Clamp(weekly.GetValue("TotalUserTextMaximumCharacters", 12000), 1000, 100_000),
            configuration["AiPricing:CatalogVersion"]
                ?? configuration["OpenAI:PricingVersion"] ?? "unconfigured",
            pricing);
    }
}
