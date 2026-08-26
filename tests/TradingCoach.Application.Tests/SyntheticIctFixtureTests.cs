using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class SyntheticIctFixtureTests
{
    private static readonly string[] ExpectedNames =
    [
        "BullishLiquiditySweepMssFvg", "BearishLiquiditySweepMssFvg", "BullishSmtReversal",
        "BearishSmtReversal", "IfvgReversal", "OrderBlockMitigation", "BreakerExample",
        "OteRetracement", "AmbiguousOutcome",
    ];

    [Fact]
    public void CatalogContainsAllNamedSyntheticResearchFixtures()
    {
        SyntheticIctFixtureCatalog.Definitions.Select(value => value.Name).Should().Equal(ExpectedNames);
        SyntheticIctFixtureCatalog.Definitions.Should().OnlyContain(value => value.ExpectedConcept.Length > 0);
    }

    [Fact]
    public void EveryFixtureProducesTenValidCandlesPerInstrument()
    {
        foreach (var definition in SyntheticIctFixtureCatalog.Definitions)
        foreach (var root in definition.RootSymbols)
        foreach (var index in Enumerable.Range(0, 10))
        {
            var candle = SyntheticIctFixtureCatalog.Resolve(root, definition.StartsAtUtc.AddMinutes(index),
                25_000m, root == "YM" ? 1m : 0.25m);
            candle.Should().NotBeNull();
            candle!.Low.Should().BeLessThanOrEqualTo(Math.Min(candle.Open, candle.Close));
            candle.High.Should().BeGreaterThanOrEqualTo(Math.Max(candle.Open, candle.Close));
            candle.Volume.Should().BePositive();
        }
    }

    [Fact]
    public void BullishNamedFixtureProducesAuditableScenarioIngredients()
    {
        var roots = new Dictionary<string, IReadOnlyList<IctAnalysisBar>>(StringComparer.OrdinalIgnoreCase)
        {
            ["NQ"] = Bars("NQ", "NQU6", 25_000m, .25m, 1),
            ["ES"] = Bars("ES", "ESU6", 6_500m, .25m, 2),
            ["YM"] = Bars("YM", "YMU6", 45_000m, 1m, 3),
        };
        var result = Pipeline().Analyze(roots, "NQ",
            new Dictionary<string, decimal> { ["NQ"] = .25m, ["ES"] = .25m, ["YM"] = 1m },
            IctTestData.Config);

        result.Features.Should().Contain(value => value.RootSymbol == "NQ"
            && value.FeatureType == IctFeatureType.LiquiditySweep);
        result.Features.Should().Contain(value => value.RootSymbol == "NQ"
            && value.FeatureType == IctFeatureType.Displacement);
        result.Features.Should().Contain(value => value.RootSymbol == "NQ"
            && value.FeatureType == IctFeatureType.FairValueGap);
        result.Features.Should().Contain(value => value.RootSymbol == "NQ"
            && value.FeatureType == IctFeatureType.ChangeInStateOfDelivery);
        result.Scenarios.Should().Contain(value => value.RootSymbol == "NQ"
            && value.Score > 0 && value.FeatureReferences.Count > 0);
    }

    private static IctAnalysisBar[] Bars(string root, string contractSymbol, decimal basePrice,
        decimal tickSize, int discriminator)
    {
        var sourceStart = new DateTimeOffset(2026, 8, 19, 22, 0, 0, TimeSpan.Zero);
        var from = new DateTimeOffset(2026, 8, 20, 9, 0, 0, TimeSpan.Zero);
        var productId = new Guid(discriminator, 0, 0, new byte[8]);
        var contractId = new Guid(discriminator + 10, 0, 0, new byte[8]);
        return Enumerable.Range(0, 70).Select(index =>
        {
            var at = from.AddMinutes(index);
            var globalIndex = (int)(at - sourceStart).TotalMinutes;
            var open = basePrice + globalIndex % 40 * tickSize;
            var close = open + (globalIndex % 2 == 0 ? tickSize : -tickSize);
            var fixture = SyntheticIctFixtureCatalog.Resolve(root, at, basePrice, tickSize);
            return new IctAnalysisBar(Guid.NewGuid(), productId, contractId, root, contractSymbol,
                MarketTimeframe.OneMinute, at, at.AddMinutes(1), fixture?.Open ?? open,
                fixture?.High ?? Math.Max(open, close) + tickSize,
                fixture?.Low ?? Math.Min(open, close) - tickSize, fixture?.Close ?? close,
                fixture?.Volume ?? 100m + globalIndex % 17, MarketDataQualityStatus.Valid,
                at.AddMinutes(1));
        }).ToArray();
    }

    private static IctDetectionPipeline Pipeline() => new(new SwingDetector(),
        new ReferenceLevelDetector(new TradingDayResolver()), new LiquidityDetector(),
        new LiquiditySweepDetector(), new DisplacementDetector(new WilderAtrCalculator()),
        new FairValueGapDetector(), new StructureDetector(), new CisdDetector(),
        new OrderBlockDetector(), new BreakerDetector(), new DealingRangeDetector(),
        new OteDetector(), new SmtDetector(), new IctScenarioEngine(new IctModelMatcher()),
        new IctScenarioOutcomeEvaluator());
}
