using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Ai;

internal sealed class WeeklyReviewAiPromptCatalog : IWeeklyReviewAiPromptCatalog
{
    private readonly WeeklyReviewAiPromptAsset _asset;

    public WeeklyReviewAiPromptCatalog(string configuredPromptVersion, string configuredSchemaVersion)
    {
        if (!string.Equals(configuredPromptVersion, "weekly-review-v1", StringComparison.Ordinal))
            throw new InvalidOperationException($"Weekly AI prompt resource '{configuredPromptVersion}' does not exist.");
        if (!string.Equals(configuredSchemaVersion, "weekly-review-output-v1", StringComparison.Ordinal))
            throw new InvalidOperationException($"Weekly AI output schema resource '{configuredSchemaVersion}' does not exist.");
        var system = Read("Ai.Prompts.WeeklyReview.v1.system.md");
        var instructions = Read("Ai.Prompts.WeeklyReview.v1.instructions.md");
        var schema = Read("Ai.Prompts.WeeklyReview.v1.output-schema.json");
        _asset = new(configuredPromptVersion, system, instructions,
            Hash($"{system}\n{instructions}"), configuredSchemaVersion, schema, Hash(schema));
    }

    public WeeklyReviewAiPromptAsset Resolve(string promptVersion, string outputSchemaVersion)
    {
        if (!string.Equals(promptVersion, _asset.PromptVersion, StringComparison.Ordinal)
            || !string.Equals(outputSchemaVersion, _asset.OutputSchemaVersion, StringComparison.Ordinal))
            throw new InvalidOperationException("The configured weekly AI prompt or schema version is unavailable.");
        return _asset;
    }

    private static string Read(string suffix)
    {
        var assembly = typeof(WeeklyReviewAiPromptCatalog).Assembly;
        var name = assembly.GetManifestResourceNames()
            .SingleOrDefault(value => value.EndsWith(suffix, StringComparison.Ordinal));
        if (name is null) throw new InvalidOperationException($"Embedded weekly AI resource '{suffix}' does not exist.");
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded weekly AI resource '{suffix}' could not be opened.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
