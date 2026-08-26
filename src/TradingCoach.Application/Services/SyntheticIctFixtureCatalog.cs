namespace TradingCoach.Application.Services;

public sealed record SyntheticIctFixtureDefinition(
    string Name,
    DateTimeOffset StartsAtUtc,
    IReadOnlyList<string> RootSymbols,
    string ExpectedConcept);

public sealed record SyntheticIctCandle(decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);

/// <summary>Named, deterministic research fixtures. These candles are synthetic and are not market truth.</summary>
public static class SyntheticIctFixtureCatalog
{
    private static readonly DateTimeOffset Day = new(2026, 8, 20, 0, 0, 0, TimeSpan.Zero);
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] Bullish =
    [
        (0, 2, -1, 1), (1, 3, 0, 2), (2, 3, -5, 1), (1, 3, 0, 2), (2, 4, 1, 3),
        (3, 4, -8, 0), (0, 72, -1, 70), (70, 78, 65, 75), (68, 90, 67, 88), (88, 92, 84, 90),
    ];
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] Bearish =
        Bullish.Select(value => (-value.Open, -value.Low, -value.High, -value.Close)).ToArray();
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] Ifvg =
    [
        (0, 2, -1, 1), (1, 5, 0, 4), (6, 8, 6, 7), (7, 8, 5, 6), (6, 7, 1, 2),
        (2, 3, -1, 0), (0, 2, -2, 1), (1, 4, 0, 3), (3, 5, 2, 4), (4, 5, 3, 4),
    ];
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] OrderBlock =
    [
        (4, 5, 1, 2), (2, 3, 0, 1), (1, 8, 1, 7), (8, 12, 8, 11), (11, 13, 10, 12),
        (12, 13, 2, 4), (4, 10, 3, 9), (9, 12, 8, 11), (11, 13, 10, 12), (12, 14, 11, 13),
    ];
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] Ote =
    [
        (0, 2, -1, 1), (1, 5, 0, 4), (4, 9, 3, 8), (8, 13, 7, 12), (12, 16, 11, 15),
        (15, 16, 8, 10), (10, 12, 5, 7), (7, 10, 4, 9), (9, 13, 8, 12), (12, 17, 11, 16),
    ];
    private static readonly (decimal Open, decimal High, decimal Low, decimal Close)[] Ambiguous =
    [
        (0, 2, -1, 1), (1, 3, 0, 2), (2, 4, 1, 3), (3, 5, 2, 4), (4, 6, 3, 5),
        (5, 7, 4, 6), (6, 20, -10, 5), (5, 7, 3, 4), (4, 6, 2, 5), (5, 7, 4, 6),
    ];

    public static IReadOnlyList<SyntheticIctFixtureDefinition> Definitions { get; } =
    [
        new("BullishLiquiditySweepMssFvg", Day.AddHours(10), ["NQ"], "Bullish sweep, displacement, MSS and FVG"),
        new("BearishLiquiditySweepMssFvg", Day.AddHours(10).AddMinutes(12), ["NQ"], "Bearish sweep, displacement, MSS and FVG"),
        new("BullishSmtReversal", Day.AddHours(10).AddMinutes(24), ["NQ", "ES", "YM"], "Relative lower-low non-confirmation"),
        new("BearishSmtReversal", Day.AddHours(10).AddMinutes(36), ["NQ", "ES", "YM"], "Relative higher-high non-confirmation"),
        new("IfvgReversal", Day.AddHours(10).AddMinutes(48), ["NQ"], "FVG close-through and inversion"),
        new("OrderBlockMitigation", Day.AddHours(11), ["NQ"], "Source candle revisit after displacement"),
        new("BreakerExample", Day.AddHours(11).AddMinutes(12), ["NQ"], "Order-block failure and directional flip"),
        new("OteRetracement", Day.AddHours(11).AddMinutes(24), ["NQ"], "62–79 percent impulse retracement"),
        new("AmbiguousOutcome", Day.AddHours(11).AddMinutes(36), ["NQ"], "Target and invalidation within one OHLC bar"),
    ];

    public static SyntheticIctCandle? Resolve(string rootSymbol, DateTimeOffset openTimeUtc,
        decimal anchorPrice, decimal tickSize)
    {
        var definition = Definitions.FirstOrDefault(value => value.RootSymbols.Contains(rootSymbol,
            StringComparer.Ordinal) && openTimeUtc >= value.StartsAtUtc
            && openTimeUtc < value.StartsAtUtc.AddMinutes(10));
        if (definition is null) return null;
        var index = (int)(openTimeUtc - definition.StartsAtUtc).TotalMinutes;
        var pattern = Pattern(definition.Name, rootSymbol);
        var value = pattern[index];
        return new(anchorPrice + value.Open * tickSize, anchorPrice + value.High * tickSize,
            anchorPrice + value.Low * tickSize, anchorPrice + value.Close * tickSize, 1_000m + index * 10m);
    }

    private static (decimal Open, decimal High, decimal Low, decimal Close)[] Pattern(string name, string root)
    {
        if (name == "BullishSmtReversal")
            return root == "NQ" ? Bullish : Bullish.Select((value, index) => index == 5
                ? (value.Open, value.High, value.Low + 1, value.Close + 1) : value).ToArray();
        if (name == "BearishSmtReversal")
            return root == "NQ" ? Bearish : Bearish.Select((value, index) => index == 5
                ? (value.Open, value.High - 1, value.Low, value.Close - 1) : value).ToArray();
        return name switch
        {
            "BullishLiquiditySweepMssFvg" => Bullish,
            "BearishLiquiditySweepMssFvg" => Bearish,
            "IfvgReversal" => Ifvg,
            "OrderBlockMitigation" => OrderBlock,
            "BreakerExample" => OrderBlock.Select((value, index) => index >= 5
                ? (-value.Open, -value.Low, -value.High, -value.Close) : value).ToArray(),
            "OteRetracement" => Ote,
            "AmbiguousOutcome" => Ambiguous,
            _ => throw new InvalidOperationException($"Unknown synthetic ICT fixture '{name}'."),
        };
    }
}
