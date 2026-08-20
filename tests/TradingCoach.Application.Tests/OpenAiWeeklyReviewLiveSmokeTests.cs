using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Infrastructure.Ai;
using Xunit.Abstractions;

namespace TradingCoach.Application.Tests;

public sealed class OpenAiWeeklyReviewLiveSmokeTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    [Trait("Category", "LiveOpenAI")]
    public async Task OptInSyntheticResponsesSmokeTest()
    {
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        var optedIn = string.Equals(Environment.GetEnvironmentVariable("OPENAI_LIVE_SMOKE_TEST"),
            "true", StringComparison.OrdinalIgnoreCase);
        if (!optedIn || string.IsNullOrWhiteSpace(apiKey))
        {
            output.WriteLine("Live OpenAI smoke test was not requested; no provider call was made.");
            return;
        }

        var tradeId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var configuration = new ConfigurationManager
        {
            ["OpenAI:ApiKey"] = apiKey,
        };
        var provider = new OpenAiWeeklyReviewAiProvider(configuration);
        var prompt = new WeeklyReviewAiPromptCatalog("weekly-review-v1", "weekly-review-output-v1")
            .Resolve("weekly-review-v1", "weekly-review-output-v1");
        var input = JsonSerializer.Serialize(new
        {
            weeklyReviewId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            outputLanguage = "English",
            summary = new { tradeCount = 1, netProfitLoss = 10m, winRate = 1m },
            trades = new[]
            {
                new { tradeId, instrument = "SYNTHETIC", followedTradingPlan = true, netProfitLoss = 10m },
            },
            deterministicFindings = Array.Empty<object>(),
        }, JsonOptions);
        var model = Environment.GetEnvironmentVariable("OPENAI_LIVE_SMOKE_MODEL") ?? "gpt-5.6-terra";
        var result = await provider.AnalyzeAsync(new(
            prompt.SystemPrompt, prompt.Instructions, input, prompt.OutputSchemaJson,
            prompt.PromptVersion, prompt.OutputSchemaVersion, model, "low", 800,
            $"weekly-ai-live-smoke-{Guid.NewGuid():N}", false, []), CancellationToken.None);
        var parsed = JsonSerializer.Deserialize<WeeklyReviewAiOutput>(result.StructuredOutputJson, JsonOptions);
        var validation = new WeeklyReviewAiOutputValidator().Validate(parsed!, new(
            "weekly-review-output-v1", new HashSet<Guid> { tradeId }, 1, new HashSet<decimal> { 10m }));

        validation.IsValid.Should().BeTrue(string.Join("; ", validation.Errors));
        output.WriteLine("Live synthetic smoke usage: input={0}, cached={1}, output={2}, reasoning={3}",
            result.Usage.InputTokens, result.Usage.CachedInputTokens,
            result.Usage.OutputTokens, result.Usage.ReasoningTokens);
    }
}
