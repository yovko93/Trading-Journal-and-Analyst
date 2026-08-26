using System.Globalization;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal static class IctDetectorSupport
{
    public static string Key(IctFeatureType type, IctAnalysisBar bar, decimal? low = null,
        decimal? high = null, string? discriminator = null) => string.Join('|',
        type, bar.RootSymbol, bar.Timeframe, bar.ContractSymbol, bar.CloseTimeUtc.ToString("O", CultureInfo.InvariantCulture),
        Format(low), Format(high), discriminator ?? string.Empty);

    public static string Key(IctFeatureType type, string root, MarketTimeframe timeframe,
        string contract, DateTimeOffset at, decimal? low = null, decimal? high = null,
        string? discriminator = null) => string.Join('|', type, root, timeframe, contract,
        at.ToString("O", CultureInfo.InvariantCulture), Format(low), Format(high), discriminator ?? string.Empty);

    public static IReadOnlyList<IctBarEvidence> Evidence(IctAnalysisBar bar, IctEvidenceRole role) =>
        bar.EvidenceBarIds.Distinct().Order().Select(id => new IctBarEvidence(id, role)).ToArray();

    public static IReadOnlyList<IctBarEvidence> Evidence(params (IctAnalysisBar Bar, IctEvidenceRole Role)[] values) =>
        values.SelectMany(value => Evidence(value.Bar, value.Role))
            .DistinctBy(value => (value.MarketBarId, value.Role)).ToArray();

    public static string Format(decimal? value) => value?.ToString("0.############################", CultureInfo.InvariantCulture) ?? string.Empty;

    public static DateTimeOffset ResolveLocal(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static int IndexAtOrBefore(IReadOnlyList<IctAnalysisBar> bars, DateTimeOffset at)
    {
        for (var index = bars.Count - 1; index >= 0; index--)
            if (bars[index].CloseTimeUtc <= at) return index;
        return -1;
    }
}

public sealed class WilderAtrCalculator : IAtrCalculator
{
    public string AlgorithmCode => "ATR";
    public string AlgorithmVersion => "ATR-WILDER-v1";

    public IReadOnlyList<decimal?> Calculate(IReadOnlyList<IctAnalysisBar> bars, int period)
    {
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        var output = new decimal?[bars.Count];
        if (bars.Count == 0) return output;
        var trueRanges = new decimal[bars.Count];
        for (var index = 0; index < bars.Count; index++)
        {
            var current = bars[index];
            trueRanges[index] = index == 0 || bars[index - 1].FuturesContractId != current.FuturesContractId
                ? current.High - current.Low
                : Math.Max(current.High - current.Low,
                    Math.Max(Math.Abs(current.High - bars[index - 1].Close), Math.Abs(current.Low - bars[index - 1].Close)));
        }
        if (bars.Count < period) return output;
        var atr = trueRanges.Take(period).Average(); output[period - 1] = atr;
        for (var index = period; index < bars.Count; index++)
        {
            if (bars[index - 1].FuturesContractId != bars[index].FuturesContractId)
            {
                if (index + period > bars.Count) break;
                atr = trueRanges.Skip(index).Take(period).Average();
                output[index + period - 1] = atr; index += period - 1; continue;
            }
            atr = ((atr * (period - 1)) + trueRanges[index]) / period; output[index] = atr;
        }
        return output;
    }
}

public sealed class SwingDetector : ISwingDetector
{
    public string AlgorithmCode => "SWING";
    public string AlgorithmVersion => "SWING-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>();
        var left = configuration.SwingLeftBars; var right = configuration.SwingRightBars;
        for (var index = left; index + right < bars.Count; index++)
        {
            var pivot = bars[index];
            var window = bars.Skip(index - left).Take(left + right + 1).ToArray();
            if (window.Any(value => value.FuturesContractId != pivot.FuturesContractId || value.HasGapBefore)) continue;
            var neighbors = window.Where((_, position) => position != left).ToArray();
            var type = pivot.High > neighbors.Max(value => value.High) ? IctFeatureType.SwingHigh
                : pivot.Low < neighbors.Min(value => value.Low) ? IctFeatureType.SwingLow : (IctFeatureType?)null;
            if (type is null) continue;
            var direction = type == IctFeatureType.SwingHigh ? IctDirection.Bearish : IctDirection.Bullish;
            var price = type == IctFeatureType.SwingHigh ? pivot.High : pivot.Low;
            var confirmation = bars[index + right].CloseTimeUtc;
            output.Add(new(IctDetectorSupport.Key(type.Value, pivot, price, price), pivot.RootSymbol,
                pivot.ContractSymbol, type.Value, pivot.Timeframe, direction, pivot.CloseTimeUtc,
                confirmation, null, price, price, price, IctFeatureState.Confirmed, null,
                AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["pivotTimeUtc"] = pivot.OpenTimeUtc, ["confirmationTimeUtc"] = confirmation,
                    ["leftBars"] = left, ["rightBars"] = right, ["strictExtreme"] = true },
                window.SelectMany(value => IctDetectorSupport.Evidence(value,
                    value == pivot ? IctEvidenceRole.Anchor : IctEvidenceRole.Confirmation)).ToArray(), []));
        }
        return output;
    }
}

public sealed class ReferenceLevelDetector(ITradingDayResolver tradingDayResolver) : IReferenceLevelDetector
{
    public string AlgorithmCode => "REFERENCE";
    public string AlgorithmVersion => "REFERENCE-v1";

    public (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedSessionRange> Sessions,
        IReadOnlyList<IctDetectedWarning> Warnings) Detect(IReadOnlyList<IctAnalysisBar> bars,
        IctEngineConfiguration configuration)
    {
        if (bars.Count == 0) return ([], [], []);
        var ordered = bars.OrderBy(value => value.OpenTimeUtc).ToArray();
        var features = new List<IctDetectedFeature>(); var sessions = new List<IctDetectedSessionRange>();
        var warnings = new List<IctDetectedWarning>();
        AddPreviousDayAndWeek(ordered, features, warnings);
        AddSessions(ordered, features, sessions, warnings);
        AddReferenceOpens(ordered, features, configuration);
        return (features, sessions, warnings);
    }

    private void AddPreviousDayAndWeek(IReadOnlyList<IctAnalysisBar> bars, List<IctDetectedFeature> features,
        List<IctDetectedWarning> warnings)
    {
        var dayGroups = bars.GroupBy(value => tradingDayResolver.GetTradingDay(value.OpenTimeUtc, value.RootSymbol).CmeTradingDate)
            .OrderBy(value => value.Key).ToArray();
        for (var index = 1; index < dayGroups.Length; index++)
        {
            var previous = dayGroups[index - 1].OrderBy(value => value.OpenTimeUtc).ToArray();
            var current = dayGroups[index].OrderBy(value => value.OpenTimeUtc).ToArray();
            if (previous.Any(value => value.HasGapBefore || value.QualityStatus == MarketDataQualityStatus.Incomplete))
            {
                warnings.Add(new(IctWarningCode.MissingSessionBars,
                    $"Previous-day levels for {current[0].RootSymbol} {dayGroups[index].Key:yyyy-MM-dd} were suppressed because the prior session is incomplete.",
                    previous[0].OpenTimeUtc, previous[^1].CloseTimeUtc)); continue;
            }
            var at = current[0].CloseTimeUtc;
            AddLevel(features, IctFeatureType.PreviousDayHigh, previous.Max(value => value.High), previous.MaxBy(value => value.High)!, at, "PDH");
            AddLevel(features, IctFeatureType.PreviousDayLow, previous.Min(value => value.Low), previous.MinBy(value => value.Low)!, at, "PDL");
            AddLevel(features, IctFeatureType.PreviousDayOpen, previous[0].Open, previous[0], at, "PreviousOpen");
            AddLevel(features, IctFeatureType.PreviousDayClose, previous[^1].Close, previous[^1], at, "PreviousClose");
        }

        static DateOnly WeekStart(DateOnly date)
        {
            var offset = ((int)date.DayOfWeek + 6) % 7; return date.AddDays(-offset);
        }
        var weekGroups = dayGroups.GroupBy(value => WeekStart(value.Key)).OrderBy(value => value.Key).ToArray();
        for (var index = 1; index < weekGroups.Length; index++)
        {
            var previous = weekGroups[index - 1].SelectMany(value => value).OrderBy(value => value.OpenTimeUtc).ToArray();
            var current = weekGroups[index].SelectMany(value => value).OrderBy(value => value.OpenTimeUtc).ToArray();
            if (previous.Length == 0 || current.Length == 0 || previous.Any(value => value.HasGapBefore)) continue;
            var at = current[0].CloseTimeUtc;
            AddLevel(features, IctFeatureType.PreviousWeekHigh, previous.Max(value => value.High), previous.MaxBy(value => value.High)!, at, "PWH");
            AddLevel(features, IctFeatureType.PreviousWeekLow, previous.Min(value => value.Low), previous.MinBy(value => value.Low)!, at, "PWL");
            AddLevel(features, IctFeatureType.PreviousWeekOpen, previous[0].Open, previous[0], at, "PreviousWeekOpen");
            AddLevel(features, IctFeatureType.PreviousWeekClose, previous[^1].Close, previous[^1], at, "PreviousWeekClose");
        }
    }

    private static void AddSessions(IctAnalysisBar[] bars, List<IctDetectedFeature> features,
        List<IctDetectedSessionRange> sessions, List<IctDetectedWarning> warnings)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var firstDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(bars[0].OpenTimeUtc, zone).DateTime).AddDays(-1);
        var lastDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(bars[^1].CloseTimeUtc, zone).DateTime).AddDays(1);
        for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
        foreach (var definition in MarketSessionCatalog.Analytical)
        {
            var start = IctDetectorSupport.ResolveLocal(date, definition.StartLocal, zone);
            var endDate = definition.CrossesMidnight ? date.AddDays(1) : date;
            var end = IctDetectorSupport.ResolveLocal(endDate, definition.EndLocal, zone);
            if (end <= start) end = end.AddDays(1);
            if (end > bars[^1].CloseTimeUtc || start < bars[0].OpenTimeUtc) continue;
            var values = bars.Where(value => value.OpenTimeUtc >= start && value.CloseTimeUtc <= end).ToArray();
            if (values.Length == 0) continue;
            var expected = (int)((end - start).TotalSeconds / (int)values[0].Timeframe);
            if (values.Length != expected || values.Any(value => value.HasGapBefore || value.QualityStatus == MarketDataQualityStatus.Incomplete))
            {
                warnings.Add(new(IctWarningCode.MissingSessionBars,
                    $"{definition.Code} {date:yyyy-MM-dd} is incomplete and was not emitted as a completed range.", start, end));
                continue;
            }
            var highBar = values.MaxBy(value => value.High)!; var lowBar = values.MinBy(value => value.Low)!;
            sessions.Add(new(values[0].RootSymbol, definition.Code, endDate, start, end, values[0].Open,
                highBar.High, lowBar.Low, values[^1].Close, values.SelectMany(value => value.EvidenceBarIds).Distinct().ToArray()));
            AddLevel(features, IctFeatureType.SessionHigh, highBar.High, highBar, end, $"{definition.Code}High", definition.Code);
            AddLevel(features, IctFeatureType.SessionLow, lowBar.Low, lowBar, end, $"{definition.Code}Low", definition.Code);
        }
    }

    private static void AddReferenceOpens(IReadOnlyList<IctAnalysisBar> bars, List<IctDetectedFeature> features,
        IctEngineConfiguration configuration)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var dates = bars.Select(value => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value.OpenTimeUtc, zone).DateTime))
            .Distinct().Order().ToArray();
        foreach (var date in dates)
        {
            AddOpen(IctFeatureType.MidnightOpen, date, new TimeOnly(0, 0), "MidnightOpen");
            AddOpen(IctFeatureType.NewYork0930Open, date, new TimeOnly(9, 30), "NewYork0930Open");
            AddOpen(IctFeatureType.NewYork1000Open, date, new TimeOnly(10, 0), "NewYork1000Open");
            AddOpen(IctFeatureType.DailyOpen, date.AddDays(-1), new TimeOnly(18, 0), $"DailyOpen:{date:yyyy-MM-dd}");
            if (date.DayOfWeek == DayOfWeek.Monday)
                AddOpen(IctFeatureType.WeeklyOpen, date.AddDays(-1), new TimeOnly(18, 0), $"WeeklyOpen:{date:yyyy-MM-dd}");
        }
        void AddOpen(IctFeatureType type, DateOnly date, TimeOnly time, string code)
        {
            var target = IctDetectorSupport.ResolveLocal(date, time, zone);
            var tolerance = TimeSpan.FromMinutes(configuration.ReferenceOpenToleranceMinutes);
            var bar = bars.Where(value => value.OpenTimeUtc >= target - tolerance && value.OpenTimeUtc <= target + tolerance)
                .OrderBy(value => Math.Abs((value.OpenTimeUtc - target).Ticks)).ThenBy(value => value.OpenTimeUtc).FirstOrDefault();
            if (bar is null) return;
            AddLevel(features, type, bar.Open, bar, bar.CloseTimeUtc, code);
        }
    }

    private static void AddLevel(List<IctDetectedFeature> features, IctFeatureType type, decimal price,
        IctAnalysisBar source, DateTimeOffset availableAt, string code, string? sessionCode = null)
    {
        var highSide = type is IctFeatureType.PreviousDayHigh or IctFeatureType.PreviousWeekHigh
            or IctFeatureType.SessionHigh;
        var lowSide = type is IctFeatureType.PreviousDayLow or IctFeatureType.PreviousWeekLow
            or IctFeatureType.SessionLow;
        features.Add(new(IctDetectorSupport.Key(type, source.RootSymbol, source.Timeframe,
            source.ContractSymbol, availableAt, price, price, code), source.RootSymbol,
            source.ContractSymbol, type, source.Timeframe, highSide ? IctDirection.Bearish
                : lowSide ? IctDirection.Bullish : IctDirection.Neutral, availableAt, availableAt,
            null, price, price, price, IctFeatureState.Confirmed, null, "REFERENCE", "REFERENCE-v1",
            new Dictionary<string, object?> { ["levelCode"] = code, ["sessionCode"] = sessionCode,
                ["sourceOpenTimeUtc"] = source.OpenTimeUtc },
            IctDetectorSupport.Evidence(source, IctEvidenceRole.Anchor), []));
    }
}

public sealed class LiquidityDetector : ILiquidityDetector
{
    public string AlgorithmCode => "LIQUIDITY";
    public string AlgorithmVersion => "LIQUIDITY-v1";

    public (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedLiquidityPool> Pools) Detect(
        IReadOnlyList<IctDetectedFeature> structuralAndReferenceFeatures, decimal tickSize,
        IctEngineConfiguration configuration)
    {
        var extra = new List<IctDetectedFeature>(); var sources = structuralAndReferenceFeatures
            .Where(value => ToLiquidityType(value) is not null).OrderBy(value => value.ConfirmedAtUtc).ThenBy(value => value.Key).ToArray();
        var tolerance = tickSize * configuration.LiquidityToleranceTicks;
        foreach (var type in new[] { IctFeatureType.SwingHigh, IctFeatureType.SwingLow })
        {
            var values = sources.Where(value => value.FeatureType == type).ToArray();
            var consumed = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < values.Length; index++)
            {
                if (consumed.Contains(values[index].Key)) continue;
                var cluster = values.Skip(index).Where(value => !consumed.Contains(value.Key)
                    && Math.Abs(value.Price!.Value - values[index].Price!.Value) <= tolerance).ToArray();
                if (cluster.Length < 2) continue;
                foreach (var value in cluster) consumed.Add(value.Key);
                var price = cluster.Average(value => value.Price!.Value); var last = cluster[^1];
                var equalType = type == IctFeatureType.SwingHigh ? IctFeatureType.EqualHighs : IctFeatureType.EqualLows;
                extra.Add(new(IctDetectorSupport.Key(equalType, last.RootSymbol, last.Timeframe,
                    last.ContractSymbol, last.ConfirmedAtUtc!.Value, price, price, cluster.Length.ToString(CultureInfo.InvariantCulture)),
                    last.RootSymbol, last.ContractSymbol, equalType, last.Timeframe,
                    type == IctFeatureType.SwingHigh ? IctDirection.Bearish : IctDirection.Bullish,
                    cluster[0].DetectedAtUtc, last.ConfirmedAtUtc, null, price, price, price,
                    IctFeatureState.Confirmed, cluster.Length, AlgorithmCode, AlgorithmVersion,
                    new Dictionary<string, object?> { ["toleranceTicks"] = configuration.LiquidityToleranceTicks,
                        ["touchCount"] = cluster.Length, ["firstOccurrenceUtc"] = cluster[0].DetectedAtUtc,
                        ["lastOccurrenceUtc"] = last.DetectedAtUtc },
                    cluster.SelectMany(value => value.BarEvidence).DistinctBy(value => (value.MarketBarId, value.Role)).ToArray(),
                    cluster.Select(value => (value.Key, "ComponentSwing")).ToArray()));
            }
        }
        var all = sources.Concat(extra).OrderBy(value => value.ConfirmedAtUtc).ThenBy(value => value.Key).ToArray();
        var pools = all.Select(value => new IctDetectedLiquidityPool($"POOL|{value.Key}", value.Key,
            value.RootSymbol, ToLiquidityType(value)!.Value,
            value.Direction == IctDirection.Bearish ? IctDirection.Bearish : IctDirection.Bullish,
            value.Price!.Value, value.ConfirmedAtUtc ?? value.DetectedAtUtc, null,
            value.Strength is null ? 1 : decimal.ToInt32(value.Strength.Value))).ToArray();
        return (extra, pools);
    }

    private static LiquidityType? ToLiquidityType(IctDetectedFeature value) => value.FeatureType switch
    {
        IctFeatureType.SwingHigh => LiquidityType.SwingHigh,
        IctFeatureType.SwingLow => LiquidityType.SwingLow,
        IctFeatureType.EqualHighs => LiquidityType.EqualHighs,
        IctFeatureType.EqualLows => LiquidityType.EqualLows,
        IctFeatureType.PreviousDayHigh => LiquidityType.PreviousDayHigh,
        IctFeatureType.PreviousDayLow => LiquidityType.PreviousDayLow,
        IctFeatureType.PreviousWeekHigh => LiquidityType.PreviousWeekHigh,
        IctFeatureType.PreviousWeekLow => LiquidityType.PreviousWeekLow,
        IctFeatureType.SessionHigh when Session(value).Equals("Asia", StringComparison.OrdinalIgnoreCase) => LiquidityType.AsiaHigh,
        IctFeatureType.SessionLow when Session(value).Equals("Asia", StringComparison.OrdinalIgnoreCase) => LiquidityType.AsiaLow,
        IctFeatureType.SessionHigh when Session(value).Equals("London", StringComparison.OrdinalIgnoreCase) => LiquidityType.LondonHigh,
        IctFeatureType.SessionLow when Session(value).Equals("London", StringComparison.OrdinalIgnoreCase) => LiquidityType.LondonLow,
        IctFeatureType.SessionHigh => LiquidityType.SessionHigh,
        IctFeatureType.SessionLow => LiquidityType.SessionLow,
        _ => null,
    };

    private static string Session(IctDetectedFeature value) => value.Evidence.TryGetValue("sessionCode", out var session)
        ? session?.ToString() ?? string.Empty : string.Empty;
}

public sealed class LiquiditySweepDetector : ILiquiditySweepDetector
{
    public string AlgorithmCode => "SWEEP";
    public string AlgorithmVersion => "SWEEP-v1";

    public (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedLiquidityPool> Pools) Detect(
        IReadOnlyList<IctAnalysisBar> bars, IReadOnlyList<IctDetectedLiquidityPool> pools,
        decimal tickSize, IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>(); var updated = new List<IctDetectedLiquidityPool>();
        foreach (var pool in pools.OrderBy(value => value.FormedAtUtc).ThenBy(value => value.Key))
        {
            var candidates = bars.Where(value => value.CloseTimeUtc > pool.FormedAtUtc).ToArray();
            IctAnalysisBar? trigger = null; IctAnalysisBar? confirmation = null; decimal excursion = 0;
            for (var index = 0; index < candidates.Length; index++)
            {
                var bar = candidates[index]; if (bar.HasGapBefore || bar.QualityStatus == MarketDataQualityStatus.Incomplete) continue;
                if (pool.ExpectedSweepDirection == IctDirection.Bearish
                    && bar.High >= pool.Price + tickSize * configuration.SweepMinimumTicks)
                {
                    trigger = bar; excursion = bar.High - pool.Price;
                    confirmation = candidates.Skip(index).Take(configuration.SweepConfirmationBars + 1)
                        .FirstOrDefault(value => value.Close < pool.Price); break;
                }
                if (pool.ExpectedSweepDirection == IctDirection.Bullish
                    && bar.Low <= pool.Price - tickSize * configuration.SweepMinimumTicks)
                {
                    trigger = bar; excursion = pool.Price - bar.Low;
                    confirmation = candidates.Skip(index).Take(configuration.SweepConfirmationBars + 1)
                        .FirstOrDefault(value => value.Close > pool.Price); break;
                }
            }
            if (trigger is null || confirmation is null) { updated.Add(pool); continue; }
            var feature = new IctDetectedFeature(IctDetectorSupport.Key(IctFeatureType.LiquiditySweep,
                confirmation, pool.Price, pool.Price, pool.Key), trigger.RootSymbol, trigger.ContractSymbol,
                IctFeatureType.LiquiditySweep, trigger.Timeframe, pool.ExpectedSweepDirection,
                trigger.CloseTimeUtc, confirmation.CloseTimeUtc, null, pool.Price, pool.Price, pool.Price,
                IctFeatureState.Confirmed, excursion / tickSize, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["liquidityPoolKey"] = pool.Key,
                    ["liquidityType"] = pool.Type.ToString(), ["maximumExcursion"] = excursion,
                    ["maximumExcursionTicks"] = excursion / tickSize, ["closeBackInside"] = true },
                IctDetectorSupport.Evidence((trigger, IctEvidenceRole.Trigger), (confirmation, IctEvidenceRole.Confirmation)),
                [(pool.SourceFeatureKey, "SweptLiquidity")]);
            output.Add(feature);
            var higherType = pool.Type switch
            {
                LiquidityType.AsiaHigh => IctFeatureType.AsiaHighSweep,
                LiquidityType.AsiaLow => IctFeatureType.AsiaLowSweep,
                LiquidityType.LondonHigh => IctFeatureType.LondonHighSweep,
                LiquidityType.LondonLow => IctFeatureType.LondonLowSweep,
                LiquidityType.PreviousDayHigh => IctFeatureType.PreviousDayHighSweep,
                LiquidityType.PreviousDayLow => IctFeatureType.PreviousDayLowSweep,
                LiquidityType.PreviousWeekHigh => IctFeatureType.PreviousWeekHighSweep,
                LiquidityType.PreviousWeekLow => IctFeatureType.PreviousWeekLowSweep,
                _ => (IctFeatureType?)null,
            };
            if (higherType is not null)
                output.Add(feature with { Key = feature.Key.Replace(nameof(IctFeatureType.LiquiditySweep), higherType.ToString(), StringComparison.Ordinal),
                    FeatureType = higherType.Value, AlgorithmCode = "SESSION-SWEEP", AlgorithmVersion = "SESSION-SWEEP-v1",
                    SourceFeatures = [(feature.Key, "GenericSweep")] });
            updated.Add(pool with { SweptAtUtc = confirmation.CloseTimeUtc });
        }
        return (output, updated);
    }
}

public sealed class DisplacementDetector(IAtrCalculator atrCalculator) : IDisplacementDetector
{
    public string AlgorithmCode => "DISPLACEMENT";
    public string AlgorithmVersion => "DISPLACEMENT-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        decimal tickSize, IctEngineConfiguration configuration)
    {
        var atr = atrCalculator.Calculate(bars, configuration.AtrPeriod); var output = new List<IctDetectedFeature>();
        for (var index = 0; index < bars.Count; index++)
        {
            var value = bars[index]; if (atr[index] is null || atr[index] <= 0 || value.Range <= 0 || value.HasGapBefore) continue;
            var closeLocation = (value.Close - value.Low) / value.Range;
            var bullish = value.Close > value.Open && value.Body >= atr[index] * configuration.DisplacementBodyAtrMultiplier
                && value.Range >= atr[index] * configuration.DisplacementRangeAtrMultiplier
                && closeLocation >= configuration.BullishCloseLocationMinimum;
            var bearish = value.Close < value.Open && value.Body >= atr[index] * configuration.DisplacementBodyAtrMultiplier
                && value.Range >= atr[index] * configuration.DisplacementRangeAtrMultiplier
                && closeLocation <= configuration.BearishCloseLocationMaximum;
            if (!bullish && !bearish) continue;
            var prior = bars.Skip(Math.Max(0, index - configuration.SwingLeftBars - configuration.SwingRightBars))
                .Take(Math.Min(index, configuration.SwingLeftBars + configuration.SwingRightBars)).ToArray();
            var penetrated = prior.Length > 0 && (bullish ? value.Close > prior.Max(item => item.High) : value.Close < prior.Min(item => item.Low));
            output.Add(new(IctDetectorSupport.Key(IctFeatureType.Displacement, value, value.Low, value.High),
                value.RootSymbol, value.ContractSymbol, IctFeatureType.Displacement, value.Timeframe,
                bullish ? IctDirection.Bullish : IctDirection.Bearish, value.CloseTimeUtc, value.CloseTimeUtc,
                null, value.Close, value.Low, value.High, IctFeatureState.Confirmed,
                value.Body / atr[index]!.Value, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["atr"] = atr[index], ["atrPeriod"] = configuration.AtrPeriod,
                    ["body"] = value.Body, ["range"] = value.Range, ["bodyAtrMultiple"] = value.Body / atr[index]!.Value,
                    ["rangeAtrMultiple"] = value.Range / atr[index]!.Value, ["closeLocation"] = closeLocation,
                    ["structurePenetration"] = penetrated, ["tickSize"] = tickSize },
                IctDetectorSupport.Evidence(value, IctEvidenceRole.Trigger), []));
        }
        return output;
    }
}

public sealed class FairValueGapDetector : IFairValueGapDetector
{
    public string AlgorithmCode => "FVG";
    public string AlgorithmVersion => "FVG-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, decimal tickSize,
        IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>(); var displacementTimes = displacement
            .Select(value => (value.DetectedAtUtc, value.Direction)).ToHashSet();
        for (var index = 2; index < bars.Count; index++)
        {
            var a = bars[index - 2]; var b = bars[index - 1]; var c = bars[index];
            if (a.FuturesContractId != b.FuturesContractId || b.FuturesContractId != c.FuturesContractId
                || b.HasGapBefore || c.HasGapBefore) continue;
            var bullish = c.Low > a.High; var bearish = c.High < a.Low;
            if (!bullish && !bearish) continue;
            var lower = bullish ? a.High : c.High; var upper = bullish ? c.Low : a.Low;
            if ((upper - lower) / tickSize < configuration.MinimumFvgTicks) continue;
            var direction = bullish ? IctDirection.Bullish : IctDirection.Bearish; var midpoint = (lower + upper) / 2m;
            DateTimeOffset? partialAt = null; DateTimeOffset? midpointAt = null; DateTimeOffset? fullAt = null; DateTimeOffset? invalidatedAt = null;
            IctAnalysisBar? lifecycleBar = null;
            foreach (var future in bars.Skip(index + 1).TakeWhile(value => value.FuturesContractId == c.FuturesContractId))
            {
                var touched = bullish ? future.Low < upper : future.High > lower;
                var midpointTouched = bullish ? future.Low <= midpoint : future.High >= midpoint;
                var fully = bullish ? future.Low <= lower : future.High >= upper;
                var inverted = bullish ? future.Close < lower - tickSize * configuration.InverseFvgConfirmationTicks
                    : future.Close > upper + tickSize * configuration.InverseFvgConfirmationTicks;
                if (touched) partialAt ??= future.CloseTimeUtc;
                if (midpointTouched) midpointAt ??= future.CloseTimeUtc;
                if (fully) fullAt ??= future.CloseTimeUtc;
                if (inverted) { invalidatedAt = future.CloseTimeUtc; lifecycleBar = future; break; }
                if (fully) lifecycleBar = future;
            }
            var state = invalidatedAt is not null ? IctFeatureState.Invalidated
                : partialAt is not null ? IctFeatureState.Mitigated : IctFeatureState.Confirmed;
            var key = IctDetectorSupport.Key(IctFeatureType.FairValueGap, c, lower, upper);
            var barEvidence = IctDetectorSupport.Evidence((a, IctEvidenceRole.Boundary), (b, IctEvidenceRole.Trigger),
                (c, IctEvidenceRole.Boundary)).ToList();
            if (lifecycleBar is not null) barEvidence.AddRange(IctDetectorSupport.Evidence(lifecycleBar,
                invalidatedAt is null ? IctEvidenceRole.Context : IctEvidenceRole.Invalidation));
            output.Add(new(key, c.RootSymbol, c.ContractSymbol, IctFeatureType.FairValueGap, c.Timeframe,
                direction, c.CloseTimeUtc, c.CloseTimeUtc, invalidatedAt, midpoint, lower, upper, state,
                (upper - lower) / tickSize, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["gapSizeTicks"] = (upper - lower) / tickSize,
                    ["midpoint"] = midpoint, ["middleCandleDisplacement"] = displacementTimes.Contains((b.CloseTimeUtc, direction)),
                    ["middleCandleVolume"] = b.Volume, ["partialAtUtc"] = partialAt,
                    ["consequentEncroachmentAtUtc"] = midpointAt, ["fullyMitigatedAtUtc"] = fullAt,
                    ["invalidatedAtUtc"] = invalidatedAt, ["lifecycle"] = invalidatedAt is not null ? IctFvgState.Invalidated.ToString()
                        : fullAt is not null ? IctFvgState.FullyMitigated.ToString()
                        : midpointAt is not null ? IctFvgState.ConsequentEncroachmentReached.ToString()
                        : partialAt is not null ? IctFvgState.PartiallyMitigated.ToString() : IctFvgState.Open.ToString() },
                barEvidence.DistinctBy(value => (value.MarketBarId, value.Role)).ToArray(), []));
            if (invalidatedAt is null || lifecycleBar is null) continue;
            output.Add(new(IctDetectorSupport.Key(IctFeatureType.InverseFairValueGap, lifecycleBar, lower, upper, key),
                c.RootSymbol, c.ContractSymbol, IctFeatureType.InverseFairValueGap, c.Timeframe,
                bullish ? IctDirection.Bearish : IctDirection.Bullish, lifecycleBar.CloseTimeUtc,
                lifecycleBar.CloseTimeUtc, null, midpoint, lower, upper, IctFeatureState.Confirmed,
                (upper - lower) / tickSize, "IFVG", "IFVG-v1",
                new Dictionary<string, object?> { ["sourceFvgKey"] = key, ["confirmationTicks"] = configuration.InverseFvgConfirmationTicks,
                    ["triggerClose"] = lifecycleBar.Close },
                IctDetectorSupport.Evidence(lifecycleBar, IctEvidenceRole.Trigger), [(key, "SourceFvg")]));
        }
        return output;
    }
}
