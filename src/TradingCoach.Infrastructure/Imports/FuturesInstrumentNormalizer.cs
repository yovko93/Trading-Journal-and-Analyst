using System.Text.RegularExpressions;
using TradingCoach.Application.Abstractions;

namespace TradingCoach.Infrastructure.Importing;

public sealed partial class FuturesInstrumentNormalizer : IInstrumentNormalizer
{
    private static readonly string[] KnownRoots = ["MNQ", "MYM", "MES", "NQ", "YM", "ES"];

    public InstrumentNormalizationResult Normalize(string symbol, string? contractSymbol = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

        var cleanedSymbol = symbol.Trim().TrimStart('/').ToUpperInvariant();
        var cleanedContract = string.IsNullOrWhiteSpace(contractSymbol)
            ? null
            : contractSymbol.Trim().TrimStart('/').ToUpperInvariant();
        var candidate = cleanedContract ?? cleanedSymbol;
        var compact = NonAlphaNumeric().Replace(candidate, string.Empty);
        var knownRoot = KnownRoots.FirstOrDefault(root =>
            compact.StartsWith(root, StringComparison.OrdinalIgnoreCase));
        var genericContractMatch = FuturesContract().Match(compact);
        var inferredRoot = knownRoot
            ?? (genericContractMatch.Success ? genericContractMatch.Groups[1].Value : LeadingLetters().Match(compact).Value);
        var root = string.IsNullOrWhiteSpace(inferredRoot) ? cleanedSymbol : inferredRoot;

        var exactContract = cleanedContract;
        if (exactContract is null && !string.Equals(cleanedSymbol, root, StringComparison.Ordinal))
        {
            exactContract = cleanedSymbol;
        }

        return new InstrumentNormalizationResult(root, exactContract);
    }

    [GeneratedRegex("[^A-Z0-9]")]
    private static partial Regex NonAlphaNumeric();

    [GeneratedRegex("^[A-Z]+")]
    private static partial Regex LeadingLetters();

    [GeneratedRegex("^([A-Z]+)[FGHJKMNQUVXZ]\\d{1,4}$")]
    private static partial Regex FuturesContract();
}
