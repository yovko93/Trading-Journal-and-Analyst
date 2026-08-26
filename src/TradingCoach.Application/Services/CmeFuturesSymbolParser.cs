using System.Text.RegularExpressions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public sealed partial class CmeFuturesSymbolParser : ICmeFuturesSymbolParser
{
    private static readonly Dictionary<char, int> Months = new()
    {
        ['F'] = 1, ['G'] = 2, ['H'] = 3, ['J'] = 4, ['K'] = 5, ['M'] = 6,
        ['N'] = 7, ['Q'] = 8, ['U'] = 9, ['V'] = 10, ['X'] = 11, ['Z'] = 12,
    };
    private static readonly HashSet<string> SupportedRoots =
        new(StringComparer.OrdinalIgnoreCase) { "NQ", "ES", "YM", "MNQ", "MES", "MYM" };

    public CmeContractSymbol Parse(string symbol, int referenceYear)
    {
        if (referenceYear is < 1900 or > 2200) throw new DomainValidationException("Reference year is invalid.");
        var normalized = symbol?.Trim().TrimStart('/').ToUpperInvariant() ?? string.Empty;
        var match = ContractPattern().Match(normalized);
        if (!match.Success) throw new DomainValidationException("The futures contract symbol is invalid.");
        var root = match.Groups[1].Value;
        if (!SupportedRoots.Contains(root)) throw new DomainValidationException("The futures contract root is unsupported.");
        var monthCode = match.Groups[2].Value[0];
        if (!Months.TryGetValue(monthCode, out var month)) throw new DomainValidationException("The futures month code is invalid.");
        var yearToken = match.Groups[3].Value;
        var year = ResolveYear(yearToken, referenceYear);
        return new(root, monthCode.ToString(), month, year, normalized);
    }

    private static int ResolveYear(string token, int referenceYear) => token.Length switch
    {
        1 => Enumerable.Range(referenceYear - 4, 10)
            .Where(value => value % 10 == int.Parse(token, System.Globalization.CultureInfo.InvariantCulture))
            .OrderBy(value => Math.Abs(value - referenceYear)).ThenBy(value => value).First(),
        2 => 2000 + int.Parse(token, System.Globalization.CultureInfo.InvariantCulture),
        4 => int.Parse(token, System.Globalization.CultureInfo.InvariantCulture),
        _ => throw new DomainValidationException("Three-digit futures years are ambiguous and are not accepted."),
    };

    [GeneratedRegex("^([A-Z]{1,4})([FGHJKMNQUVXZ])(\\d{1,4})$", RegexOptions.CultureInvariant)]
    private static partial Regex ContractPattern();
}
