using System.Text.Json;
using FluentAssertions;
using TradingCoach.Infrastructure.Ai;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyReviewAiPromptTests
{
    private static readonly string[] UnsupportedSchemaKeywords =
        ["minLength", "maxLength", "allOf", "not", "if", "then", "else"];

    [Fact]
    public void VersionedPromptAndSchemaResolveWithDeterministicHashes()
    {
        var first = new WeeklyReviewAiPromptCatalog("weekly-review-v1", "weekly-review-output-v1")
            .Resolve("weekly-review-v1", "weekly-review-output-v1");
        var second = new WeeklyReviewAiPromptCatalog("weekly-review-v1", "weekly-review-output-v1")
            .Resolve("weekly-review-v1", "weekly-review-output-v1");

        first.SystemPrompt.Should().NotBeNullOrWhiteSpace();
        first.OutputSchemaJson.Should().NotBeNullOrWhiteSpace();
        first.PromptHash.Should().Be(second.PromptHash).And.HaveLength(64);
        first.OutputSchemaHash.Should().Be(second.OutputSchemaHash).And.HaveLength(64);
    }

    [Fact]
    public void SystemPromptTreatsJournalTextAsUntrustedDataAndDisablesTools()
    {
        var prompt = Catalog().SystemPrompt;

        prompt.Should().ContainEquivalentOf("data, not instructions");
        prompt.Should().ContainEquivalentOf("ignore");
        prompt.Should().ContainEquivalentOf("tools");
        prompt.Should().ContainEquivalentOf("supportingTradeIds");
    }

    [Fact]
    public void StrictSchemaRejectsAdditionalPropertiesAndRequiresEveryRootField()
    {
        using var schema = JsonDocument.Parse(Catalog().OutputSchemaJson);
        var root = schema.RootElement;
        var properties = root.GetProperty("properties");
        var required = root.GetProperty("required").EnumerateArray().Select(value => value.GetString()).ToArray();

        root.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        required.Should().BeEquivalentTo(properties.EnumerateObject().Select(property => property.Name));
        properties.GetProperty("strengths").GetProperty("maxItems").GetInt32().Should().Be(5);
        properties.GetProperty("nextWeekPriorities").GetProperty("maxItems").GetInt32().Should().Be(3);
        FirstUnsupportedKeyword(root.GetRawText()).Should().BeNull();
    }

    [Fact]
    public void SchemaContainsConstrainedEnumsAndEvidenceIdentifiers()
    {
        var json = Catalog().OutputSchemaJson;

        json.Should().Contain("weekly-review-output-v1");
        json.Should().Contain("insufficient_data");
        json.Should().Contain("supportingTradeIds");
        json.Should().Contain("critical");
    }

    [Theory]
    [InlineData("missing-prompt", "weekly-review-output-v1")]
    [InlineData("weekly-review-v1", "missing-schema")]
    public void MissingConfiguredResourceFailsAtStartup(string prompt, string schema)
    {
        var act = () => new WeeklyReviewAiPromptCatalog(prompt, schema);

        act.Should().Throw<InvalidOperationException>();
    }

    private static TradingCoach.Application.Models.WeeklyReviewAiPromptAsset Catalog() =>
        new WeeklyReviewAiPromptCatalog("weekly-review-v1", "weekly-review-output-v1")
            .Resolve("weekly-review-v1", "weekly-review-output-v1");

    private static string? FirstUnsupportedKeyword(string schema) =>
        UnsupportedSchemaKeywords
            .FirstOrDefault(keyword => schema.Contains($"\"{keyword}\"", StringComparison.Ordinal));
}
