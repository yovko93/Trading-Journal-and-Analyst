using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class StructureDetector : IStructureDetector
{
    public string AlgorithmCode => "STRUCTURE";
    public string AlgorithmVersion => "STRUCTURE-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> swings, IReadOnlyList<IctDetectedFeature> displacement,
        IReadOnlyList<IctDetectedFeature> sweeps, IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>(); var broken = new HashSet<string>(StringComparer.Ordinal);
        var state = IctStructureState.Neutral;
        foreach (var bar in bars.OrderBy(value => value.CloseTimeUtc))
        {
            var available = swings.Where(value => value.ConfirmedAtUtc <= bar.CloseTimeUtc).ToArray();
            var high = available.Where(value => value.FeatureType == IctFeatureType.SwingHigh && !broken.Contains(value.Key))
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            var low = available.Where(value => value.FeatureType == IctFeatureType.SwingLow && !broken.Contains(value.Key))
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            IctDirection? direction = high is not null && bar.Close > high.Price ? IctDirection.Bullish
                : low is not null && bar.Close < low.Price ? IctDirection.Bearish : null;
            if (direction is null) continue;
            var brokenSwing = direction == IctDirection.Bullish ? high! : low!;
            var hasDisplacement = displacement.Any(value => value.Direction == direction
                && value.DetectedAtUtc == bar.CloseTimeUtc);
            var recentSweep = sweeps.Where(value => value.FeatureType == IctFeatureType.LiquiditySweep
                && value.Direction == direction && value.ConfirmedAtUtc <= bar.CloseTimeUtc)
                .OrderByDescending(value => value.ConfirmedAtUtc).FirstOrDefault();
            var lowerLowOrHigherHigh = HasReversalContext(available, direction.Value);
            var reversal = direction == IctDirection.Bullish ? state == IctStructureState.Bearish
                : state == IctStructureState.Bullish;
            var mss = reversal && hasDisplacement && (recentSweep is not null || lowerLowOrHigherHigh);
            var type = mss ? IctFeatureType.MarketStructureShift : IctFeatureType.BreakOfStructure;
            var source = new List<(string FeatureKey, string Role)> { (brokenSwing.Key, "BrokenSwing") };
            var displacementFeature = displacement.FirstOrDefault(value => value.Direction == direction
                && value.DetectedAtUtc == bar.CloseTimeUtc);
            if (displacementFeature is not null) source.Add((displacementFeature.Key, "Displacement"));
            if (recentSweep is not null && mss) source.Add((recentSweep.Key, "LiquidityContext"));
            output.Add(new(IctDetectorSupport.Key(type, bar, brokenSwing.Price, brokenSwing.Price,
                    brokenSwing.Key), bar.RootSymbol, bar.ContractSymbol, type, bar.Timeframe, direction.Value,
                bar.CloseTimeUtc, bar.CloseTimeUtc, null, brokenSwing.Price, brokenSwing.Price,
                brokenSwing.Price, IctFeatureState.Confirmed, null, mss ? "MSS" : "BOS",
                mss ? "MSS-v1" : "BOS-v1",
                new Dictionary<string, object?> { ["breakPrice"] = brokenSwing.Price,
                    ["closeBased"] = true, ["triggerClose"] = bar.Close,
                    ["priorStructureState"] = state.ToString(), ["displacementRequiredForMss"] = true,
                    ["displacementPresent"] = hasDisplacement, ["liquidityOrExtremeContext"] = recentSweep is not null || lowerLowOrHigherHigh },
                IctDetectorSupport.Evidence(bar, IctEvidenceRole.Trigger), source));
            broken.Add(brokenSwing.Key);
            state = direction == IctDirection.Bullish ? IctStructureState.Bullish : IctStructureState.Bearish;
        }
        return output;
    }

    private static bool HasReversalContext(IReadOnlyList<IctDetectedFeature> swings, IctDirection direction)
    {
        var type = direction == IctDirection.Bullish ? IctFeatureType.SwingLow : IctFeatureType.SwingHigh;
        var latest = swings.Where(value => value.FeatureType == type).OrderByDescending(value => value.DetectedAtUtc)
            .Take(2).ToArray();
        if (latest.Length < 2) return false;
        return direction == IctDirection.Bullish ? latest[0].Price < latest[1].Price : latest[0].Price > latest[1].Price;
    }
}

public sealed class CisdDetector : ICisdDetector
{
    public string AlgorithmCode => "CISD";
    public string AlgorithmVersion => "CISD-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>();
        foreach (var impulse in displacement.OrderBy(value => value.DetectedAtUtc))
        {
            var impulseIndex = bars.ToList().FindIndex(value => value.CloseTimeUtc == impulse.DetectedAtUtc);
            if (impulseIndex < 1) continue;
            var start = Math.Max(0, impulseIndex - configuration.OrderBlockLookbackBars);
            var reference = bars.Skip(start).Take(impulseIndex - start)
                .Where(value => impulse.Direction == IctDirection.Bullish ? value.Close < value.Open : value.Close > value.Open)
                .LastOrDefault();
            if (reference is null) continue;
            var trigger = bars.Skip(impulseIndex).FirstOrDefault(value =>
                impulse.Direction == IctDirection.Bullish ? value.Close > reference.Open : value.Close < reference.Open);
            if (trigger is null) continue;
            output.Add(new(IctDetectorSupport.Key(IctFeatureType.ChangeInStateOfDelivery, trigger,
                    reference.Open, reference.Open, reference.OpenTimeUtc.ToString("O")), trigger.RootSymbol,
                trigger.ContractSymbol, IctFeatureType.ChangeInStateOfDelivery, trigger.Timeframe,
                impulse.Direction, reference.CloseTimeUtc, trigger.CloseTimeUtc, null, reference.Open,
                reference.Open, reference.Open, IctFeatureState.Confirmed, null, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["deliverySequenceDirection"] = impulse.Direction == IctDirection.Bullish ? "Bearish" : "Bullish",
                    ["referenceOpen"] = reference.Open, ["referenceCandleUtc"] = reference.OpenTimeUtc,
                    ["closeConfirmation"] = true, ["displacementRequired"] = true },
                IctDetectorSupport.Evidence((reference, IctEvidenceRole.Anchor), (trigger, IctEvidenceRole.Trigger)),
                [(impulse.Key, "Displacement")]));
        }
        return output.DistinctBy(value => value.Key).ToArray();
    }
}

public sealed class OrderBlockDetector : IOrderBlockDetector
{
    public string AlgorithmCode => "ORDER-BLOCK";
    public string AlgorithmVersion => "OB-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> displacement, IReadOnlyList<IctDetectedFeature> structureEvents,
        IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>();
        foreach (var structuralEvent in structureEvents.OrderBy(value => value.DetectedAtUtc))
        {
            var impulse = displacement.Where(value => value.Direction == structuralEvent.Direction
                    && value.DetectedAtUtc <= structuralEvent.DetectedAtUtc)
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            if (impulse is null) continue;
            var impulseIndex = bars.ToList().FindIndex(value => value.CloseTimeUtc == impulse.DetectedAtUtc);
            if (impulseIndex < 1) continue;
            var start = Math.Max(0, impulseIndex - configuration.OrderBlockLookbackBars);
            var anchor = bars.Skip(start).Take(impulseIndex - start).Where(value =>
                structuralEvent.Direction == IctDirection.Bullish ? value.Close < value.Open : value.Close > value.Open).LastOrDefault();
            if (anchor is null) continue;
            var lifecycle = IctOrderBlockState.Active; DateTimeOffset? touchedAt = null;
            DateTimeOffset? invalidatedAt = null; IctAnalysisBar? lifecycleBar = null;
            foreach (var future in bars.Skip(impulseIndex + 1))
            {
                var touched = future.High >= anchor.Low && future.Low <= anchor.High;
                var invalidated = structuralEvent.Direction == IctDirection.Bullish
                    ? future.Close < anchor.Low : future.Close > anchor.High;
                if (touched && lifecycle == IctOrderBlockState.Active)
                { lifecycle = IctOrderBlockState.Touched; touchedAt = future.CloseTimeUtc; lifecycleBar = future; }
                if (invalidated) { lifecycle = IctOrderBlockState.Invalidated; invalidatedAt = future.CloseTimeUtc; lifecycleBar = future; break; }
            }
            var evidence = IctDetectorSupport.Evidence(anchor, IctEvidenceRole.Anchor).ToList();
            if (lifecycleBar is not null) evidence.AddRange(IctDetectorSupport.Evidence(lifecycleBar,
                invalidatedAt is null ? IctEvidenceRole.Context : IctEvidenceRole.Invalidation));
            output.Add(new(IctDetectorSupport.Key(IctFeatureType.OrderBlock, anchor, anchor.Low, anchor.High,
                    structuralEvent.Key), anchor.RootSymbol, anchor.ContractSymbol, IctFeatureType.OrderBlock,
                anchor.Timeframe, structuralEvent.Direction, structuralEvent.DetectedAtUtc,
                structuralEvent.ConfirmedAtUtc, invalidatedAt, (anchor.High + anchor.Low) / 2m,
                anchor.Low, anchor.High, invalidatedAt is null
                    ? lifecycle == IctOrderBlockState.Active ? IctFeatureState.Confirmed : IctFeatureState.Mitigated
                    : IctFeatureState.Invalidated, null, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["zoneMode"] = "FullCandleRange", ["bodyLow"] = Math.Min(anchor.Open, anchor.Close),
                    ["bodyHigh"] = Math.Max(anchor.Open, anchor.Close), ["lifecycle"] = lifecycle.ToString(),
                    ["touchedAtUtc"] = touchedAt, ["invalidatedAtUtc"] = invalidatedAt,
                    ["invalidationRule"] = structuralEvent.Direction == IctDirection.Bullish
                        ? "CLOSE_BELOW_LOWER_BOUNDARY" : "CLOSE_ABOVE_UPPER_BOUNDARY" },
                evidence.DistinctBy(value => (value.MarketBarId, value.Role)).ToArray(),
                [(impulse.Key, "SourceDisplacement"), (structuralEvent.Key, "SourceStructureEvent")]));
        }
        return output.DistinctBy(value => value.Key).ToArray();
    }
}

public sealed class BreakerDetector : IBreakerDetector
{
    public string AlgorithmCode => "BREAKER";
    public string AlgorithmVersion => "BREAKER-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctAnalysisBar> bars,
        IReadOnlyList<IctDetectedFeature> orderBlocks, IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>();
        foreach (var block in orderBlocks.Where(value => value.State == IctFeatureState.Invalidated
                     && value.InvalidatedAtUtc is not null))
        {
            var flipped = block.Direction == IctDirection.Bullish ? IctDirection.Bearish : IctDirection.Bullish;
            var structuralSource = block.SourceFeatures.FirstOrDefault(value => value.Role == "SourceStructureEvent").FeatureKey;
            if (string.IsNullOrEmpty(structuralSource)) continue;
            var touch = bars.Where(value => value.CloseTimeUtc > block.InvalidatedAtUtc
                    && value.High >= block.PriceLow && value.Low <= block.PriceHigh)
                .OrderBy(value => value.CloseTimeUtc).FirstOrDefault();
            if (touch is null) continue;
            output.Add(new(IctDetectorSupport.Key(IctFeatureType.Breaker, touch, block.PriceLow,
                    block.PriceHigh, block.Key), touch.RootSymbol, touch.ContractSymbol, IctFeatureType.Breaker,
                touch.Timeframe, flipped, touch.CloseTimeUtc, touch.CloseTimeUtc, null,
                block.Price, block.PriceLow, block.PriceHigh, IctFeatureState.Confirmed, null,
                AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["sourceOrderBlockKey"] = block.Key,
                    ["directionFlip"] = $"{block.Direction}->{flipped}", ["sourceInvalidatedAtUtc"] = block.InvalidatedAtUtc,
                    ["requiresSourceOrderBlock"] = true },
                IctDetectorSupport.Evidence(touch, IctEvidenceRole.Confirmation),
                [(block.Key, "SourceOrderBlock"), (structuralSource, "StructuralContext")]));
        }
        return output;
    }
}

public sealed class DealingRangeDetector : IDealingRangeDetector
{
    public string AlgorithmCode => "DEALING-RANGE";
    public string AlgorithmVersion => "DEALING-RANGE-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctDetectedFeature> swings,
        IReadOnlyList<IctDetectedFeature> structureEvents, IctEngineConfiguration configuration)
    {
        var output = new List<IctDetectedFeature>();
        foreach (var item in structureEvents.OrderBy(value => value.DetectedAtUtc))
        {
            var available = swings.Where(value => value.ConfirmedAtUtc <= item.DetectedAtUtc).ToArray();
            var low = available.Where(value => value.FeatureType == IctFeatureType.SwingLow)
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            var high = available.Where(value => value.FeatureType == IctFeatureType.SwingHigh)
                .OrderByDescending(value => value.DetectedAtUtc).FirstOrDefault();
            if (low is null || high is null || low.Price >= high.Price) continue;
            var rangeLow = low.Price!.Value; var rangeHigh = high.Price!.Value; var midpoint = (rangeLow + rangeHigh) / 2m;
            var key = IctDetectorSupport.Key(IctFeatureType.DealingRange, item.RootSymbol, item.Timeframe,
                item.ContractSymbol, item.DetectedAtUtc, rangeLow, rangeHigh, item.Key);
            var sources = new[] { (low.Key, "LowAnchor"), (high.Key, "HighAnchor"), (item.Key, "StructureEvent") };
            output.Add(new(key, item.RootSymbol, item.ContractSymbol, IctFeatureType.DealingRange,
                item.Timeframe, item.Direction, item.DetectedAtUtc, item.ConfirmedAtUtc, null, midpoint,
                rangeLow, rangeHigh, IctFeatureState.Confirmed, null, AlgorithmCode, AlgorithmVersion,
                new Dictionary<string, object?> { ["low"] = rangeLow, ["high"] = rangeHigh,
                    ["midpoint"] = midpoint, ["startTimeUtc"] = item.Direction == IctDirection.Bullish ? low.DetectedAtUtc : high.DetectedAtUtc,
                    ["endTimeUtc"] = item.Direction == IctDirection.Bullish ? high.DetectedAtUtc : low.DetectedAtUtc,
                    ["selectionRule"] = "Latest confirmed opposing swing anchors at a structure event" },
                low.BarEvidence.Concat(high.BarEvidence).DistinctBy(value => (value.MarketBarId, value.Role)).ToArray(), sources));
            AddZone(IctFeatureType.Discount, rangeLow, midpoint, 0.25m);
            AddZone(IctFeatureType.Premium, midpoint, rangeHigh, 0.75m);
            var tolerance = (rangeHigh - rangeLow) * configuration.EquilibriumToleranceFraction;
            AddZone(IctFeatureType.Equilibrium, midpoint - tolerance, midpoint + tolerance, 0.5m);

            void AddZone(IctFeatureType type, decimal zoneLow, decimal zoneHigh, decimal location)
            {
                output.Add(new(IctDetectorSupport.Key(type, item.RootSymbol, item.Timeframe, item.ContractSymbol,
                        item.DetectedAtUtc, zoneLow, zoneHigh, key), item.RootSymbol, item.ContractSymbol,
                    type, item.Timeframe, item.Direction, item.DetectedAtUtc, item.ConfirmedAtUtc, null,
                    rangeLow + (rangeHigh - rangeLow) * location, zoneLow, zoneHigh, IctFeatureState.Confirmed,
                    null, "PREMIUM-DISCOUNT", "PREMIUM-DISCOUNT-v1",
                    new Dictionary<string, object?> { ["dealingRangeKey"] = key, ["equilibrium"] = midpoint,
                        ["toleranceFraction"] = configuration.EquilibriumToleranceFraction }, [], [(key, "DealingRange")]));
            }
        }
        return output;
    }
}

public sealed class OteDetector : IOteDetector
{
    public string AlgorithmCode => "OTE";
    public string AlgorithmVersion => "OTE-v1";

    public IReadOnlyList<IctDetectedFeature> Detect(IReadOnlyList<IctDetectedFeature> dealingRanges,
        IctEngineConfiguration configuration)
    {
        return dealingRanges.Where(value => value.FeatureType == IctFeatureType.DealingRange)
            .Select(value =>
            {
                var low = value.PriceLow!.Value; var high = value.PriceHigh!.Value; var range = high - low;
                decimal zoneLow, zoneHigh, reference;
                if (value.Direction == IctDirection.Bullish)
                {
                    zoneLow = high - range * configuration.OteRetracementMax;
                    zoneHigh = high - range * configuration.OteRetracementMin;
                    reference = high - range * configuration.OteReference;
                }
                else
                {
                    zoneLow = low + range * configuration.OteRetracementMin;
                    zoneHigh = low + range * configuration.OteRetracementMax;
                    reference = low + range * configuration.OteReference;
                }
                return new IctDetectedFeature(IctDetectorSupport.Key(IctFeatureType.OteZone,
                    value.RootSymbol, value.Timeframe, value.ContractSymbol, value.DetectedAtUtc,
                    zoneLow, zoneHigh, value.Key), value.RootSymbol, value.ContractSymbol,
                    IctFeatureType.OteZone, value.Timeframe, value.Direction, value.DetectedAtUtc,
                    value.ConfirmedAtUtc, null, reference, zoneLow, zoneHigh, IctFeatureState.Confirmed,
                    null, AlgorithmCode, AlgorithmVersion,
                    new Dictionary<string, object?> { ["retracementMin"] = configuration.OteRetracementMin,
                        ["retracementMax"] = configuration.OteRetracementMax, ["referenceRatio"] = configuration.OteReference,
                        ["referencePrice"] = reference, ["sourceDealingRangeKey"] = value.Key },
                    value.BarEvidence, [(value.Key, "DealingRange")]);
            }).ToArray();
    }
}
