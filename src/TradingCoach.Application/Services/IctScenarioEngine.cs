using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class SmtDetector : ISmtDetector
{
    private static readonly string[] SupportedRoots = ["NQ", "ES", "YM"];
    private static readonly IctFeatureType[] SwingTypes = [IctFeatureType.SwingHigh, IctFeatureType.SwingLow];
    public string AlgorithmCode => "SMT";
    public string AlgorithmVersion => "SMT-v1";

    public (IReadOnlyList<IctDetectedFeature> Features, IReadOnlyList<IctDetectedWarning> Warnings) Detect(
        IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> bars,
        IReadOnlyDictionary<string, IReadOnlyList<IctDetectedFeature>> swings,
        IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>(); var warnings = new List<IctDetectedWarning>();
        var tolerance = TimeSpan.FromMinutes(configuration.SmtTimeToleranceMinutes);
        foreach (var leader in SupportedRoots)
        {
            if (!swings.TryGetValue(leader, out var leaderFeatures)) continue;
            foreach (var type in SwingTypes)
            {
                var leaderSwings = leaderFeatures.Where(value => value.FeatureType == type)
                    .OrderBy(value => value.ConfirmedAtUtc).ToArray();
                for (var index = 1; index < leaderSwings.Length; index++)
                {
                    var current = leaderSwings[index]; var prior = leaderSwings[index - 1];
                    var exceeded = type == IctFeatureType.SwingHigh ? current.Price > prior.Price : current.Price < prior.Price;
                    if (!exceeded || current.ConfirmedAtUtc is null) continue;
                    var from = current.ConfirmedAtUtc.Value - tolerance; var to = current.ConfirmedAtUtc.Value + tolerance;
                    var nonConfirming = new List<string>(); var sources = new List<(string FeatureKey, string Role)>
                        { (current.Key, "LeaderSwing"), (prior.Key, "LeaderPriorSwing") };
                    var suppress = false;
                    foreach (var other in SupportedRoots.Where(value => value != leader))
                    {
                        if (!bars.TryGetValue(other, out var otherBars) || !swings.TryGetValue(other, out var otherFeatures))
                        {
                            warnings.Add(new(IctWarningCode.MissingComparableSmtInstrument,
                                $"SMT comparison for {leader} omitted {other} because comparable data was unavailable.", from, to));
                            suppress = true; continue;
                        }
                        if (otherBars.Any(value => value.CloseTimeUtc >= from && value.OpenTimeUtc <= to
                            && (value.HasGapBefore || value.IsFirstBarAfterRoll)))
                        {
                            warnings.Add(new(otherBars.Any(value => value.CloseTimeUtc >= from && value.OpenTimeUtc <= to && value.IsFirstBarAfterRoll)
                                    ? IctWarningCode.ContractRollBoundary : IctWarningCode.MarketDataGap,
                                $"SMT comparison for {leader}/{other} was suppressed because the comparison window contains incomplete or rollover data.", from, to));
                            suppress = true; continue;
                        }
                        var comparable = otherFeatures.Where(value => value.FeatureType == type
                                && value.Timeframe == current.Timeframe
                                && value.ConfirmedAtUtc >= from && value.ConfirmedAtUtc <= to)
                            .OrderBy(value => Math.Abs((value.ConfirmedAtUtc!.Value - current.ConfirmedAtUtc.Value).Ticks)).FirstOrDefault();
                        if (comparable is null) continue;
                        var comparablePrior = otherFeatures.Where(value => value.FeatureType == type
                                && value.Timeframe == current.Timeframe
                                && value.ConfirmedAtUtc < comparable.ConfirmedAtUtc)
                            .OrderByDescending(value => value.ConfirmedAtUtc).FirstOrDefault();
                        if (comparablePrior is null) continue;
                        var otherExceeded = type == IctFeatureType.SwingHigh
                            ? comparable.Price > comparablePrior.Price : comparable.Price < comparablePrior.Price;
                        if (!otherExceeded)
                        {
                            nonConfirming.Add(other); sources.Add((comparable.Key, $"NonConfirming{other}Swing"));
                            sources.Add((comparablePrior.Key, $"{other}PriorSwing"));
                        }
                    }
                    if (suppress || nonConfirming.Count == 0) continue;
                    var direction = type == IctFeatureType.SwingHigh ? IctDirection.Bearish : IctDirection.Bullish;
                    output.Add(new(IctDetectorSupport.Key(IctFeatureType.SmtDivergence, current.RootSymbol,
                            current.Timeframe, current.ContractSymbol, current.ConfirmedAtUtc.Value,
                            current.Price, current.Price, string.Join(',', nonConfirming)), current.RootSymbol,
                        current.ContractSymbol, IctFeatureType.SmtDivergence, current.Timeframe, direction,
                        current.DetectedAtUtc, current.ConfirmedAtUtc, null, current.Price, current.Price, current.Price,
                        IctFeatureState.Confirmed, nonConfirming.Count, AlgorithmCode, AlgorithmVersion,
                        new Dictionary<string, object?> { ["leaderInstrument"] = leader,
                            ["nonConfirmingInstruments"] = nonConfirming.ToArray(), ["comparisonType"] = type.ToString(),
                            ["timeToleranceMinutes"] = configuration.SmtTimeToleranceMinutes,
                            ["relativeStructuralComparison"] = true, ["rawPointNormalization"] = false },
                        current.BarEvidence, sources));
                }
            }
        }
        return (output.DistinctBy(value => value.Key).ToArray(), warnings.Distinct().ToArray());
    }
}

public sealed class IctModelMatcher : IIctModelMatcher
{
    private static readonly IReadOnlyList<IctModelDefinition> Definitions =
    [
        new("SWEEP_MSS_FVG", "Liquidity Sweep → Displacement → MSS → FVG", "ict-v1",
            "A confirmed liquidity rejection followed by displacement, a strict market-structure shift, and a retracement imbalance.",
            ["LIQUIDITY_SWEEP", "DISPLACEMENT", "MSS", "FVG"], ["SMT", "OTE", "ORDER_BLOCK"],
            "Invalidation is the structural extreme or selected point-of-interest boundary.", "sweep>displacement>mss>fvg"),
        new("SWEEP_CISD_FVG", "Liquidity Sweep → CISD → FVG", "ict-v1",
            "A liquidity rejection followed by a confirmed delivery-state change and fair value gap.",
            ["LIQUIDITY_SWEEP", "CISD", "FVG"], ["DISPLACEMENT", "SMT"],
            "Invalidation is the swept structural extreme.", "sweep>cisd>fvg"),
        new("SMT_SWEEP_MSS", "SMT → Liquidity Sweep → MSS", "ict-v1",
            "Relative structural divergence with a local liquidity sweep and strict structure shift.",
            ["SMT", "LIQUIDITY_SWEEP", "MSS"], ["DISPLACEMENT", "FVG"],
            "Invalidation is the local structure extreme used by MSS.", "smt>sweep>mss"),
        new("OTE_CONTINUATION", "OTE Continuation", "ict-v1",
            "A continuation structure event retracing into the configured 62–79 percent impulse zone.",
            ["BOS", "OTE"], ["FVG", "ORDER_BLOCK"],
            "Invalidation is the dealing-range origin.", "bos>dealing-range>ote"),
        new("IFVG_REVERSAL", "IFVG Reversal", "ict-v1",
            "A fair value gap closes through its boundary and is confirmed as an inverse gap in reversal context.",
            ["IFVG", "DISPLACEMENT"], ["LIQUIDITY_SWEEP", "MSS", "SMT"],
            "Invalidation is a close back through the inverse gap.", "fvg>close-through>ifvg"),
        new("ORDER_BLOCK_REPRICING", "Order Block Repricing", "ict-v1",
            "A structure-producing displacement retraces into its strict source order block.",
            ["ORDER_BLOCK", "DISPLACEMENT", "STRUCTURE"], ["OTE", "FVG"],
            "Invalidation is a close through the configured order-block boundary.", "ob>retrace>repricing"),
        new("BREAKER_MODEL", "Breaker Continuation/Reversal", "ict-v1",
            "An invalidated order block flips direction and is revisited with structural context.",
            ["BREAKER", "STRUCTURE"], ["SMT", "FVG"],
            "Invalidation is a close through the opposite breaker boundary.", "ob>failure>breaker"),
    ];

    public IReadOnlyCollection<IctModelMatch> Match(IReadOnlyCollection<IctDetectedFeature> features,
        IctDirection direction, DateTimeOffset at)
    {
        var codes = features.Where(value => value.Direction is IctDirection.Neutral || value.Direction == direction)
            .Where(value => value.ConfirmedAtUtc <= at).Select(Code).ToHashSet(StringComparer.Ordinal);
        if (codes.Contains("BOS") || codes.Contains("MSS")) codes.Add("STRUCTURE");
        return Definitions.Select(model =>
        {
            var satisfied = model.RequiredRuleCodes.Where(codes.Contains).ToArray();
            var missing = model.RequiredRuleCodes.Where(value => !codes.Contains(value)).ToArray();
            var optional = model.OptionalRuleCodes.Where(codes.Contains).ToArray();
            return new IctModelMatch(model, missing.Length == 0, satisfied, missing, optional);
        }).ToArray();
    }

    public IReadOnlyList<IctModelDefinition> GetDefinitions() => Definitions;

    private static string Code(IctDetectedFeature feature) => feature.FeatureType switch
    {
        IctFeatureType.LiquiditySweep or IctFeatureType.AsiaHighSweep or IctFeatureType.AsiaLowSweep
            or IctFeatureType.LondonHighSweep or IctFeatureType.LondonLowSweep
            or IctFeatureType.PreviousDayHighSweep or IctFeatureType.PreviousDayLowSweep
            or IctFeatureType.PreviousWeekHighSweep or IctFeatureType.PreviousWeekLowSweep => "LIQUIDITY_SWEEP",
        IctFeatureType.Displacement => "DISPLACEMENT",
        IctFeatureType.MarketStructureShift => "MSS",
        IctFeatureType.BreakOfStructure => "BOS",
        IctFeatureType.ChangeInStateOfDelivery => "CISD",
        IctFeatureType.FairValueGap => "FVG",
        IctFeatureType.InverseFairValueGap => "IFVG",
        IctFeatureType.SmtDivergence => "SMT",
        IctFeatureType.OrderBlock => "ORDER_BLOCK",
        IctFeatureType.Breaker => "BREAKER",
        IctFeatureType.OteZone => "OTE",
        _ => feature.FeatureType is IctFeatureType.BreakOfStructure or IctFeatureType.MarketStructureShift ? "STRUCTURE" : feature.FeatureType.ToString().ToUpperInvariant(),
    };
}

public sealed class IctScenarioEngine(IIctModelMatcher modelMatcher) : IIctScenarioEngine
{
    public string AlgorithmCode => "SCENARIO";
    public string AlgorithmVersion => "SCENARIO-v1";

    public IReadOnlyList<IctDetectedScenario> Evaluate(string rootSymbol,
        IReadOnlyList<IctAnalysisBar> bars, IReadOnlyList<IctDetectedFeature> features,
        IctEngineConfiguration configuration)
    {
        var rootFeatures = features.Where(value => value.RootSymbol == rootSymbol).ToArray();
        var evaluationPoints = rootFeatures.Where(value => value.FeatureType is IctFeatureType.LiquiditySweep
                or IctFeatureType.Displacement or IctFeatureType.MarketStructureShift
                or IctFeatureType.ChangeInStateOfDelivery)
            .Select(value => (At: value.ConfirmedAtUtc ?? value.DetectedAtUtc, value.Direction))
            .Distinct().OrderBy(value => value.At).ToArray();
        var output = new List<IctDetectedScenario>();
        foreach (var point in evaluationPoints)
        {
            var available = rootFeatures.Where(value => (value.ConfirmedAtUtc ?? value.DetectedAtUtc) <= point.At
                && (value.InvalidatedAtUtc is null || value.InvalidatedAtUtc > point.At)).ToArray();
            var recentCutoff = point.At.AddHours(-6);
            var recent = available.Where(value => (value.ConfirmedAtUtc ?? value.DetectedAtUtc) >= recentCutoff).ToArray();
            var sweep = Latest(recent, IctFeatureType.LiquiditySweep, point.Direction);
            var displacement = Latest(recent, IctFeatureType.Displacement, point.Direction);
            var mss = Latest(recent, IctFeatureType.MarketStructureShift, point.Direction);
            var cisd = Latest(recent, IctFeatureType.ChangeInStateOfDelivery, point.Direction);
            var fvg = LatestPoi(recent, point.Direction);
            var smt = Latest(recent, IctFeatureType.SmtDivergence, point.Direction);
            var orderBlock = Latest(recent, IctFeatureType.OrderBlock, point.Direction);
            var ote = Latest(recent, IctFeatureType.OteZone, point.Direction);
            var priceBar = bars.LastOrDefault(value => value.CloseTimeUtc <= point.At);
            var locationType = point.Direction == IctDirection.Bullish ? IctFeatureType.Discount : IctFeatureType.Premium;
            var location = available.Where(value => value.FeatureType == locationType && priceBar is not null
                    && priceBar.Close >= value.PriceLow && priceBar.Close <= value.PriceHigh)
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            var htf = available.Any(value => value.FeatureType is IctFeatureType.BreakOfStructure or IctFeatureType.MarketStructureShift
                && value.Direction == point.Direction && (int)value.Timeframe > (int)(priceBar?.Timeframe ?? MarketTimeframe.OneMinute));
            var session = priceBar is not null && IsActiveTradingWindow(priceBar.CloseTimeUtc);
            var factors = new[]
            {
                Factor(point.Direction == IctDirection.Bullish ? "SELL_SIDE_SWEEP" : "BUY_SIDE_SWEEP", 2, sweep),
                Factor($"{point.Direction.ToString().ToUpperInvariant()}_DISPLACEMENT", 2, displacement),
                Factor($"{point.Direction.ToString().ToUpperInvariant()}_MSS", 3, mss),
                Factor($"{point.Direction.ToString().ToUpperInvariant()}_CISD", 2, cisd),
                Factor($"{point.Direction.ToString().ToUpperInvariant()}_FVG", 1, fvg),
                Factor($"{point.Direction.ToString().ToUpperInvariant()}_SMT", 2, smt),
                Factor("ORDER_BLOCK", 1, orderBlock), Factor("OTE_OVERLAP", 1, ote),
                Factor(locationType.ToString().ToUpperInvariant(), 1, location),
                new IctScenarioFactorValue("HTF_ALIGNMENT", 1, htf, htf ? available.Where(value =>
                    value.Direction == point.Direction && (int)value.Timeframe > (int)(priceBar?.Timeframe ?? MarketTimeframe.OneMinute))
                    .Select(value => value.Key).Take(1).ToArray() : []),
                new IctScenarioFactorValue("SESSION_TIMING", 1, session, []),
            };
            var score = factors.Where(value => value.Satisfied).Sum(value => value.Weight);
            var required = sweep is not null && displacement is not null && (mss is not null || cisd is not null) && fvg is not null;
            var models = modelMatcher.Match(recent, point.Direction, point.At);
            var model = models.Where(value => value.IsComplete).OrderByDescending(value => value.Model.RequiredRuleCodes.Count).FirstOrDefault()
                ?? models.OrderBy(value => value.MissingRequiredConditions.Count).First();
            var zones = new[] { fvg, orderBlock, ote }.Where(value => value?.PriceLow is not null && value.PriceHigh is not null).Cast<IctDetectedFeature>().ToArray();
            var (entryLow, entryHigh) = Intersect(zones);
            var invalidation = available.Where(value => point.Direction == IctDirection.Bullish
                    ? value.FeatureType == IctFeatureType.SwingLow && value.Price < priceBar?.Close
                    : value.FeatureType == IctFeatureType.SwingHigh && value.Price > priceBar?.Close)
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            var objectives = available.Where(value => point.Direction == IctDirection.Bullish
                    ? IsHighLiquidity(value.FeatureType) && value.Price > (priceBar?.Close ?? decimal.MaxValue)
                    : IsLowLiquidity(value.FeatureType) && value.Price < (priceBar?.Close ?? decimal.MinValue))
                .OrderBy(value => Math.Abs(value.Price!.Value - priceBar!.Close)).Take(3)
                .Select(value => (value.Price!.Value, value.Key)).ToArray();
            var state = required && score >= configuration.MinimumScenarioScore
                ? IctScenarioState.Eligible : score == 0 ? IctScenarioState.NoTrade : IctScenarioState.Watching;
            var type = point.Direction == IctDirection.Bullish
                ? (sweep is not null ? IctScenarioType.BullishReversal : IctScenarioType.BullishContinuation)
                : (sweep is not null ? IctScenarioType.BearishReversal : IctScenarioType.BearishContinuation);
            var refs = factors.SelectMany(value => value.EvidenceFeatureKeys.Select(key => (key, value.RuleCode)))
                .Distinct().ToArray();
            output.Add(new($"SCENARIO|{rootSymbol}|{point.Direction}|{point.At:O}", rootSymbol, point.At,
                state == IctScenarioState.NoTrade ? IctScenarioType.NoTrade : type, point.Direction, score,
                entryLow, entryHigh, invalidation?.Price, state, AlgorithmVersion, model.Model.Code,
                invalidation is null ? "NO_STRUCTURAL_INVALIDATION" : point.Direction == IctDirection.Bullish
                    ? "CLOSE_BELOW_STRUCTURAL_LOW" : "CLOSE_ABOVE_STRUCTURAL_HIGH", invalidation?.Key,
                factors, objectives, refs));
        }
        return output.DistinctBy(value => value.Key).ToArray();
    }

    private static IctScenarioFactorValue Factor(string code, int weight, IctDetectedFeature? feature) =>
        new(code, weight, feature is not null, feature is null ? [] : [feature.Key]);
    private static IctDetectedFeature? Latest(IEnumerable<IctDetectedFeature> features, IctFeatureType type,
        IctDirection direction) => features.Where(value => value.FeatureType == type && value.Direction == direction)
        .OrderByDescending(value => value.ConfirmedAtUtc ?? value.DetectedAtUtc).FirstOrDefault();
    private static IctDetectedFeature? LatestPoi(IEnumerable<IctDetectedFeature> features, IctDirection direction) =>
        features.Where(value => (value.FeatureType is IctFeatureType.FairValueGap or IctFeatureType.InverseFairValueGap
                or IctFeatureType.OrderBlock or IctFeatureType.Breaker) && value.Direction == direction)
            .OrderByDescending(value => value.ConfirmedAtUtc ?? value.DetectedAtUtc).FirstOrDefault();

    private static (decimal? Low, decimal? High) Intersect(IctDetectedFeature[] zones)
    {
        if (zones.Length == 0) return (null, null);
        var low = zones.Max(value => value.PriceLow!.Value); var high = zones.Min(value => value.PriceHigh!.Value);
        if (low <= high) return (low, high);
        var latest = zones.OrderByDescending(value => value.DetectedAtUtc).First(); return (latest.PriceLow, latest.PriceHigh);
    }

    private static bool IsActiveTradingWindow(DateTimeOffset at)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);
        return MarketSessionCatalog.Analytical.Any(value => !value.CrossesMidnight && time >= value.StartLocal && time < value.EndLocal);
    }
    private static bool IsHighLiquidity(IctFeatureType type) => type is IctFeatureType.SwingHigh or IctFeatureType.EqualHighs
        or IctFeatureType.PreviousDayHigh or IctFeatureType.PreviousWeekHigh or IctFeatureType.SessionHigh;
    private static bool IsLowLiquidity(IctFeatureType type) => type is IctFeatureType.SwingLow or IctFeatureType.EqualLows
        or IctFeatureType.PreviousDayLow or IctFeatureType.PreviousWeekLow or IctFeatureType.SessionLow;
}

public sealed class IctScenarioOutcomeEvaluator : IIctScenarioOutcomeEvaluator
{
    public IReadOnlyList<IctDetectedScenarioOutcome> Evaluate(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedScenario> scenarios, int expiryBars)
    {
        var output = new List<IctDetectedScenarioOutcome>();
        foreach (var scenario in scenarios)
        {
            if (scenario.State is IctScenarioState.Watching or IctScenarioState.NoTrade
                || scenario.EntryZoneLow is null || scenario.EntryZoneHigh is null || scenario.InvalidationPrice is null)
            {
                output.Add(new(scenario.Key, null, null, null, null, null, IctScenarioOutcomeStatus.NotTriggered)); continue;
            }
            var future = bars.Where(value => value.CloseTimeUtc > scenario.EvaluatedAtUtc).Take(expiryBars).ToArray();
            var triggerIndex = Array.FindIndex(future, value => value.High >= scenario.EntryZoneLow && value.Low <= scenario.EntryZoneHigh);
            if (triggerIndex < 0) { output.Add(new(scenario.Key, null, null, null, null, null, IctScenarioOutcomeStatus.NotTriggered)); continue; }
            var triggeredAt = future[triggerIndex].CloseTimeUtc; var entry = (scenario.EntryZoneLow.Value + scenario.EntryZoneHigh.Value) / 2m;
            DateTimeOffset? targetAt = null; DateTimeOffset? invalidationAt = null; decimal mfe = 0; decimal mae = 0;
            var status = IctScenarioOutcomeStatus.Expired;
            var firstTarget = scenario.Objectives.Count == 0 ? 0m : scenario.Objectives[0].Price;
            foreach (var bar in future.Skip(triggerIndex))
            {
                var target = scenario.Objectives.Count > 0 && (scenario.Direction == IctDirection.Bullish
                    ? bar.High >= firstTarget : bar.Low <= firstTarget);
                var invalidation = scenario.Direction == IctDirection.Bullish
                    ? bar.Low <= scenario.InvalidationPrice : bar.High >= scenario.InvalidationPrice;
                var favorable = scenario.Direction == IctDirection.Bullish ? bar.High - entry : entry - bar.Low;
                var adverse = scenario.Direction == IctDirection.Bullish ? entry - bar.Low : bar.High - entry;
                mfe = Math.Max(mfe, favorable); mae = Math.Max(mae, adverse);
                if (target && invalidation)
                {
                    targetAt = invalidationAt = bar.CloseTimeUtc; status = IctScenarioOutcomeStatus.Ambiguous; break;
                }
                if (target) { targetAt = bar.CloseTimeUtc; status = IctScenarioOutcomeStatus.TargetReached; break; }
                if (invalidation) { invalidationAt = bar.CloseTimeUtc; status = IctScenarioOutcomeStatus.Invalidated; break; }
            }
            output.Add(new(scenario.Key, triggeredAt, targetAt, invalidationAt, mfe, mae, status));
        }
        return output;
    }
}
