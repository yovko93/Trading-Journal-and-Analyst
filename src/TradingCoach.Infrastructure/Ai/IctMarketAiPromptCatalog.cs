using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Ai;

internal sealed class IctMarketAiPromptCatalog : IIctMarketAiPromptCatalog
{
    private readonly IctMarketAiPromptAsset _asset;

    public IctMarketAiPromptCatalog(string promptVersion, string schemaVersion)
    {
        if (promptVersion != "ict-market-analysis-v1")
            throw new InvalidOperationException($"ICT market AI prompt '{promptVersion}' does not exist.");
        if (schemaVersion != "ict-market-analysis-output-v1")
            throw new InvalidOperationException($"ICT market AI schema '{schemaVersion}' does not exist.");
        var system = Read("Ai.Prompts.IctMarketAnalysis.v1.system.md");
        var instructions = Read("Ai.Prompts.IctMarketAnalysis.v1.instructions.md");
        var schema = Read("Ai.Prompts.IctMarketAnalysis.v1.output-schema.json");
        _asset = new(promptVersion, system, instructions, Hash(system + "\n" + instructions),
            schemaVersion, schema, Hash(schema));
    }

    public IctMarketAiPromptAsset Resolve(string promptVersion, string outputSchemaVersion) =>
        promptVersion == _asset.PromptVersion && outputSchemaVersion == _asset.OutputSchemaVersion
            ? _asset : throw new InvalidOperationException("The configured ICT market AI resources are unavailable.");

    private static string Read(string suffix)
    {
        var assembly = typeof(IctMarketAiPromptCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().SingleOrDefault(value => value.EndsWith(suffix,
            StringComparison.Ordinal)) ?? throw new InvalidOperationException($"Embedded resource '{suffix}' is missing.");
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
