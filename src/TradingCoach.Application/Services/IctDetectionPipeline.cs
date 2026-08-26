using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class IctDetectionPipeline(
    ISwingDetector swingDetector,
    IReferenceLevelDetector referenceDetector,
    ILiquidityDetector liquidityDetector,
    ILiquiditySweepDetector sweepDetector,
    IDisplacementDetector displacementDetector,
    IFairValueGapDetector fairValueGapDetector,
    IStructureDetector structureDetector,
    ICisdDetector cisdDetector,
    IOrderBlockDetector orderBlockDetector,
    IBreakerDetector breakerDetector,
    IDealingRangeDetector dealingRangeDetector,
    IOteDetector oteDetector,
    ISmtDetector smtDetector,
    IIctScenarioEngine scenarioEngine,
    IIctScenarioOutcomeEvaluator outcomeEvaluator) : IIctDetectionPipeline
{
    public IctDetectionResult Analyze(IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> barsByRoot,
        string requestedRoot, IReadOnlyDictionary<string, decimal> tickSizes,
        IctEngineConfiguration configuration)
    {
        configuration.Validate();
        var featuresByRoot = new Dictionary<string, List<IctDetectedFeature>>(StringComparer.OrdinalIgnoreCase);
        var pools = new List<IctDetectedLiquidityPool>(); var sessions = new List<IctDetectedSessionRange>();
        var warnings = new List<IctDetectedWarning>();
        foreach (var pair in barsByRoot.OrderBy(value => value.Key, StringComparer.Ordinal))
        {
            var rootFeatures = new List<IctDetectedFeature>(); featuresByRoot[pair.Key] = rootFeatures;
            foreach (var group in pair.Value.GroupBy(value => value.Timeframe).OrderBy(value => (int)value.Key))
            {
                var bars = group.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.ContractSymbol, StringComparer.Ordinal).ToArray();
                if (bars.Length < configuration.SwingLeftBars + configuration.SwingRightBars + 1)
                    warnings.Add(new(IctWarningCode.InsufficientHistory,
                        $"{pair.Key} {group.Key} has insufficient history for confirmed swings.",
                        bars.FirstOrDefault()?.OpenTimeUtc, bars.LastOrDefault()?.CloseTimeUtc));
                foreach (var gap in bars.Where(value => value.HasGapBefore))
                    warnings.Add(new(IctWarningCode.MarketDataGap,
                        $"{pair.Key} {group.Key} contains a market-data gap before {gap.OpenTimeUtc:O}.",
                        gap.OpenTimeUtc, gap.CloseTimeUtc));
                foreach (var roll in bars.Where(value => value.IsFirstBarAfterRoll))
                    warnings.Add(new(IctWarningCode.ContractRollBoundary,
                        $"{pair.Key} {group.Key} changed contracts at {roll.OpenTimeUtc:O}; cross-boundary features were suppressed.",
                        roll.OpenTimeUtc, roll.CloseTimeUtc));

                var swings = swingDetector.Detect(bars, configuration); rootFeatures.AddRange(swings);
                IReadOnlyList<IctDetectedFeature> references = [];
                if (group.Key == MarketTimeframe.OneMinute)
                {
                    var reference = referenceDetector.Detect(bars, configuration); references = reference.Features;
                    rootFeatures.AddRange(reference.Features); sessions.AddRange(reference.Sessions); warnings.AddRange(reference.Warnings);
                }
                var liquidity = liquidityDetector.Detect(swings.Concat(references).ToArray(), tickSizes[pair.Key], configuration);
                rootFeatures.AddRange(liquidity.Features);
                var sweep = sweepDetector.Detect(bars, liquidity.Pools, tickSizes[pair.Key], configuration);
                rootFeatures.AddRange(sweep.Features); pools.AddRange(sweep.Pools);
                var displacement = displacementDetector.Detect(bars, tickSizes[pair.Key], configuration);
                rootFeatures.AddRange(displacement);
                var fvg = fairValueGapDetector.Detect(bars, displacement, tickSizes[pair.Key], configuration);
                rootFeatures.AddRange(fvg);
                var structure = structureDetector.Detect(bars, swings, displacement,
                    sweep.Features.Where(value => value.FeatureType == IctFeatureType.LiquiditySweep).ToArray(), configuration);
                rootFeatures.AddRange(structure);
                var cisd = cisdDetector.Detect(bars, displacement, configuration); rootFeatures.AddRange(cisd);
                var orderBlocks = orderBlockDetector.Detect(bars, displacement, structure, configuration); rootFeatures.AddRange(orderBlocks);
                rootFeatures.AddRange(breakerDetector.Detect(bars, orderBlocks, configuration));
                var dealingRanges = dealingRangeDetector.Detect(swings, structure, configuration);
                rootFeatures.AddRange(dealingRanges); rootFeatures.AddRange(oteDetector.Detect(dealingRanges, configuration));
            }
        }

        var swingMap = featuresByRoot.ToDictionary(value => value.Key,
            value => (IReadOnlyList<IctDetectedFeature>)value.Value.Where(item => item.FeatureType is IctFeatureType.SwingHigh or IctFeatureType.SwingLow).ToArray(),
            StringComparer.OrdinalIgnoreCase);
        var smt = smtDetector.Detect(barsByRoot, swingMap, configuration);
        foreach (var feature in smt.Features)
            if (featuresByRoot.TryGetValue(feature.RootSymbol, out var root)) root.Add(feature);
        warnings.AddRange(smt.Warnings);

        if (!featuresByRoot.TryGetValue(requestedRoot, out var requestedFeatures)
            || !barsByRoot.TryGetValue(requestedRoot, out var requestedBars))
            return new([], pools, sessions, [], [], warnings);
        var baseBars = requestedBars.Where(value => value.Timeframe == MarketTimeframe.OneMinute).ToArray();
        if (baseBars.Length == 0) baseBars = requestedBars.OrderBy(value => (int)value.Timeframe).ToArray();
        var scenarios = scenarioEngine.Evaluate(requestedRoot, baseBars, requestedFeatures, configuration).ToArray();
        var outcomes = outcomeEvaluator.Evaluate(baseBars, scenarios, configuration.ScenarioExpiryBars).ToArray();
        var statusByScenario = outcomes.ToDictionary(value => value.ScenarioKey, value => value.Status, StringComparer.Ordinal);
        scenarios = scenarios.Select(value => statusByScenario.TryGetValue(value.Key, out var status)
            ? value with { State = status switch { IctScenarioOutcomeStatus.TargetReached => IctScenarioState.Completed,
                IctScenarioOutcomeStatus.Invalidated => IctScenarioState.Invalidated,
                IctScenarioOutcomeStatus.Ambiguous => IctScenarioState.Completed,
                _ when status != IctScenarioOutcomeStatus.NotTriggered && value.State == IctScenarioState.Eligible => IctScenarioState.Triggered,
                _ => value.State } } : value).ToArray();
        var all = featuresByRoot.SelectMany(value => value.Value).DistinctBy(value => value.Key)
            .OrderBy(value => value.DetectedAtUtc).ThenBy(value => value.RootSymbol, StringComparer.Ordinal)
            .ThenBy(value => value.Timeframe).ThenBy(value => value.FeatureType).ThenBy(value => value.Key, StringComparer.Ordinal).ToArray();
        return new(all, pools.DistinctBy(value => value.Key).ToArray(),
            sessions.DistinctBy(value => (value.RootSymbol, value.SessionCode, value.TradingDate)).ToArray(),
            scenarios, outcomes, warnings.Distinct().ToArray());
    }
}

public sealed class IctInputHasher : IIctInputHasher
{
    public (string MarketDataHash, string AnalysisHash) Hash(
        IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> barsByRoot,
        IctAnalysisRequest request, IctEngineConfiguration configuration)
    {
        using var market = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(market, "TradingCoach-market-data-input-v1");
        foreach (var pair in barsByRoot.OrderBy(value => value.Key, StringComparer.Ordinal))
        foreach (var bar in pair.Value.OrderBy(value => value.Timeframe).ThenBy(value => value.OpenTimeUtc)
                     .ThenBy(value => value.ContractSymbol, StringComparer.Ordinal))
        {
            Add(market, pair.Key); Add(market, bar.MarketBarId.ToString("D")); Add(market, bar.FuturesContractId.ToString("D"));
            Add(market, bar.ContractSymbol); Add(market, bar.Timeframe.ToString()); Add(market, bar.OpenTimeUtc.ToString("O"));
            Add(market, bar.CloseTimeUtc.ToString("O")); Add(market, Decimal(bar.Open)); Add(market, Decimal(bar.High));
            Add(market, Decimal(bar.Low)); Add(market, Decimal(bar.Close)); Add(market, Decimal(bar.Volume));
            Add(market, bar.QualityStatus.ToString()); Add(market, bar.ProviderUpdatedAt.ToString("O"));
            Add(market, bar.HasGapBefore.ToString(CultureInfo.InvariantCulture)); Add(market, bar.IsFirstBarAfterRoll.ToString(CultureInfo.InvariantCulture));
            foreach (var id in bar.EvidenceBarIds.Order()) Add(market, id.ToString("D"));
        }
        var marketHash = Convert.ToHexString(market.GetHashAndReset());
        using var analysis = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(analysis, "TradingCoach-ict-analysis-input-v1"); Add(analysis, marketHash);
        Add(analysis, request.Symbol.Trim().ToUpperInvariant()); Add(analysis, request.From.ToUniversalTime().ToString("O"));
        Add(analysis, request.To.ToUniversalTime().ToString("O")); Add(analysis, request.BaseTimeframe.ToString());
        Add(analysis, configuration.Version); Add(analysis, configuration.SwingLeftBars.ToString(CultureInfo.InvariantCulture));
        Add(analysis, configuration.SwingRightBars.ToString(CultureInfo.InvariantCulture)); Add(analysis, configuration.AtrPeriod.ToString(CultureInfo.InvariantCulture));
        Add(analysis, Decimal(configuration.DisplacementBodyAtrMultiplier)); Add(analysis, Decimal(configuration.DisplacementRangeAtrMultiplier));
        Add(analysis, Decimal(configuration.BullishCloseLocationMinimum)); Add(analysis, Decimal(configuration.BearishCloseLocationMaximum));
        Add(analysis, configuration.LiquidityToleranceTicks.ToString(CultureInfo.InvariantCulture)); Add(analysis, configuration.SweepMinimumTicks.ToString(CultureInfo.InvariantCulture));
        Add(analysis, configuration.SweepConfirmationBars.ToString(CultureInfo.InvariantCulture)); Add(analysis, configuration.MinimumFvgTicks.ToString(CultureInfo.InvariantCulture));
        Add(analysis, configuration.InverseFvgConfirmationTicks.ToString(CultureInfo.InvariantCulture)); Add(analysis, configuration.OrderBlockLookbackBars.ToString(CultureInfo.InvariantCulture));
        Add(analysis, configuration.SmtTimeToleranceMinutes.ToString(CultureInfo.InvariantCulture)); Add(analysis, configuration.ReferenceOpenToleranceMinutes.ToString(CultureInfo.InvariantCulture));
        Add(analysis, Decimal(configuration.EquilibriumToleranceFraction)); Add(analysis, Decimal(configuration.OteRetracementMin));
        Add(analysis, Decimal(configuration.OteRetracementMax)); Add(analysis, Decimal(configuration.OteReference));
        Add(analysis, configuration.MinimumScenarioScore.ToString(CultureInfo.InvariantCulture));
        Add(analysis, "America/New_York|CME-ETH-18:00-17:00|new-york-analytical");
        foreach (var session in MarketSessionCatalog.Analytical)
            Add(analysis, $"{session.Code}|{session.TimeZoneId}|{session.StartLocal:HH:mm:ss}|{session.EndLocal:HH:mm:ss}|{session.CrossesMidnight}");
        return (marketHash, Convert.ToHexString(analysis.GetHashAndReset()));
    }

    private static string Decimal(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
    private static void Add(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value); Span<byte> length = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
        hash.AppendData(length); hash.AppendData(bytes);
    }
}
