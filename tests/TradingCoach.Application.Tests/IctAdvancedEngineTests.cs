using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class IctStructureAndPoiTests
{
    [Fact]
    public void CloseAboveConfirmedSwingCreatesBullishBos()
    {
        var bars = IctTestData.Bars((100, 102, 99, 101), (101, 104, 100, 103),
            (103, 106, 102, 105));
        var swing = IctTestData.Feature("SH", IctFeatureType.SwingHigh, IctDirection.Bearish, 104m, 2);
        var value = new StructureDetector().Detect(bars, [swing], [], [], IctTestData.Config).Single();
        value.FeatureType.Should().Be(IctFeatureType.BreakOfStructure);
        value.Direction.Should().Be(IctDirection.Bullish); value.SourceFeatures.Should().Contain(("SH", "BrokenSwing"));
    }

    [Fact]
    public void WickWithoutCloseDoesNotBreakStructure()
    {
        var bars = IctTestData.Bars((100, 102, 99, 101), (101, 105, 100, 103));
        var swing = IctTestData.Feature("SH", IctFeatureType.SwingHigh, IctDirection.Bearish, 104m, 1);
        new StructureDetector().Detect(bars, [swing], [], [], IctTestData.Config).Should().BeEmpty();
    }

    [Fact]
    public void ReversalRequiresDisplacementBeforeMssLabel()
    {
        var bars = IctTestData.Bars((100, 101, 97, 98), (98, 100, 97, 99),
            (99, 104, 98, 103));
        var low = IctTestData.Feature("SL", IctFeatureType.SwingLow, IctDirection.Bullish, 99m, 0);
        var high = IctTestData.Feature("SH", IctFeatureType.SwingHigh, IctDirection.Bearish, 102m, 1);
        var without = new StructureDetector().Detect(bars, [low, high], [], [], IctTestData.Config);
        without.Should().Contain(value => value.Direction == IctDirection.Bullish
            && value.FeatureType == IctFeatureType.BreakOfStructure);
    }

    [Fact]
    public void CisdUsesLastOppositeCandleOpenAndCloseConfirmation()
    {
        var bars = IctTestData.Bars((102, 103, 99, 100), (100, 104, 99, 103), (103, 105, 102, 104));
        var displacement = IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 103m, 2);
        var value = new CisdDetector().Detect(bars, [displacement], IctTestData.Config).Single();
        value.Price.Should().Be(102m); value.BarEvidence.Should().HaveCount(2);
        value.SourceFeatures.Should().Contain(("D", "Displacement"));
    }

    [Fact]
    public void MissingOppositeDeliverySequenceDoesNotCreateCisd()
    {
        var bars = IctTestData.Bars((100, 102, 99, 101), (101, 104, 100, 103));
        var displacement = IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 103m, 2);
        new CisdDetector().Detect(bars, [displacement], IctTestData.Config).Should().BeEmpty();
    }

    [Fact]
    public void OrderBlockRequiresDisplacementAndStructureSource()
    {
        var bars = IctTestData.Bars((102, 103, 99, 100), (100, 105, 99, 104),
            (104, 106, 103, 105), (105, 107, 104, 106));
        var displacement = IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 104m, 2);
        var structure = IctTestData.Feature("B", IctFeatureType.BreakOfStructure, IctDirection.Bullish, 103m, 2);
        var value = new OrderBlockDetector().Detect(bars, [displacement], [structure], IctTestData.Config).Single();
        value.PriceLow.Should().Be(99m); value.PriceHigh.Should().Be(103m);
        value.SourceFeatures.Should().Contain(("D", "SourceDisplacement")).And.Contain(("B", "SourceStructureEvent"));
    }

    [Fact]
    public void OrderBlockCloseThroughRecordsInvalidation()
    {
        var bars = IctTestData.Bars((102, 103, 99, 100), (100, 105, 99, 104),
            (104, 106, 98, 98.5m));
        var displacement = IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 104m, 2);
        var structure = IctTestData.Feature("B", IctFeatureType.BreakOfStructure, IctDirection.Bullish, 103m, 2);
        new OrderBlockDetector().Detect(bars, [displacement], [structure], IctTestData.Config)
            .Single().State.Should().Be(IctFeatureState.Invalidated);
    }

    [Fact]
    public void BreakerCannotExistWithoutInvalidatedOrderBlock()
    {
        var block = IctTestData.Feature("OB", IctFeatureType.OrderBlock, IctDirection.Bullish,
            100m, 1, low: 99m, high: 101m);
        new BreakerDetector().Detect(IctTestData.Bars((100, 101, 99, 100)), [block], IctTestData.Config)
            .Should().BeEmpty();
    }

    [Fact]
    public void DealingRangeCreatesExplicitPremiumDiscountAndEquilibrium()
    {
        var low = IctTestData.Feature("L", IctFeatureType.SwingLow, IctDirection.Bullish, 100m, 1);
        var high = IctTestData.Feature("H", IctFeatureType.SwingHigh, IctDirection.Bearish, 120m, 2);
        var structure = IctTestData.Feature("B", IctFeatureType.BreakOfStructure, IctDirection.Bullish, 120m, 3);
        var result = new DealingRangeDetector().Detect([low, high], [structure], IctTestData.Config);
        result.Should().Contain(value => value.FeatureType == IctFeatureType.DealingRange && value.Price == 110m);
        result.Select(value => value.FeatureType).Should().Contain([IctFeatureType.Premium,
            IctFeatureType.Discount, IctFeatureType.Equilibrium]);
    }

    [Fact]
    public void BullishOteUsesSixtyTwoToSeventyNineRetracementFromHigh()
    {
        var range = IctTestData.Feature("R", IctFeatureType.DealingRange, IctDirection.Bullish,
            110m, 3, low: 100m, high: 120m);
        var value = new OteDetector().Detect([range], IctTestData.Config).Single();
        value.PriceLow.Should().Be(104.2m); value.PriceHigh.Should().Be(107.6m);
        value.Price.Should().Be(105.9m);
    }
}

public sealed class IctSmtAndScenarioTests
{
    [Fact]
    public void SmtComparesEachMarketsOwnStructuralReference()
    {
        var nqPrior = IctTestData.Feature("NQP", IctFeatureType.SwingHigh, IctDirection.Bearish, 100m, 1);
        var nqNow = IctTestData.Feature("NQN", IctFeatureType.SwingHigh, IctDirection.Bearish, 101m, 5);
        var esPrior = IctTestData.Feature("ESP", IctFeatureType.SwingHigh, IctDirection.Bearish, 5000m, 1)
            with { RootSymbol = "ES", ContractSymbol = "ESU6" };
        var esNow = IctTestData.Feature("ESN", IctFeatureType.SwingHigh, IctDirection.Bearish, 4999m, 5)
            with { RootSymbol = "ES", ContractSymbol = "ESU6" };
        var ymPrior = IctTestData.Feature("YMP", IctFeatureType.SwingHigh, IctDirection.Bearish, 40000m, 1)
            with { RootSymbol = "YM", ContractSymbol = "YMU6" };
        var ymNow = IctTestData.Feature("YMN", IctFeatureType.SwingHigh, IctDirection.Bearish, 40001m, 5)
            with { RootSymbol = "YM", ContractSymbol = "YMU6" };
        var bars = new Dictionary<string, IReadOnlyList<IctAnalysisBar>>
        {
            ["NQ"] = IctTestData.Bars((100, 101, 99, 100)),
            ["ES"] = IctTestData.Bars((5000, 5001, 4999, 5000)).Select(value => value with { RootSymbol = "ES", ContractSymbol = "ESU6" }).ToArray(),
            ["YM"] = IctTestData.Bars((40000, 40001, 39999, 40000)).Select(value => value with { RootSymbol = "YM", ContractSymbol = "YMU6" }).ToArray(),
        };
        var swings = new Dictionary<string, IReadOnlyList<IctDetectedFeature>>
        { ["NQ"] = [nqPrior, nqNow], ["ES"] = [esPrior, esNow], ["YM"] = [ymPrior, ymNow] };
        var value = new SmtDetector().Detect(bars, swings, IctTestData.Config).Features
            .Single(item => item.RootSymbol == "NQ");
        value.Direction.Should().Be(IctDirection.Bearish);
        ((string[])value.Evidence["nonConfirmingInstruments"]!).Should().Equal("ES");
    }

    [Fact]
    public void GapSuppressesSmtRatherThanBecomingDivergence()
    {
        var bars = new Dictionary<string, IReadOnlyList<IctAnalysisBar>>
        {
            ["NQ"] = IctTestData.Bars((100, 101, 99, 100)),
            ["ES"] = IctTestData.Bars((100, 101, 99, 100)).Select(value => value with { RootSymbol = "ES", HasGapBefore = true }).ToArray(),
            ["YM"] = IctTestData.Bars((100, 101, 99, 100)).Select(value => value with { RootSymbol = "YM" }).ToArray(),
        };
        var swings = new Dictionary<string, IReadOnlyList<IctDetectedFeature>>
        {
            ["NQ"] = [IctTestData.Feature("A", IctFeatureType.SwingHigh, IctDirection.Bearish, 100, 0), IctTestData.Feature("B", IctFeatureType.SwingHigh, IctDirection.Bearish, 101, 1)],
            ["ES"] = [IctTestData.Feature("C", IctFeatureType.SwingHigh, IctDirection.Bearish, 100, 0) with { RootSymbol = "ES" }, IctTestData.Feature("D", IctFeatureType.SwingHigh, IctDirection.Bearish, 99, 1) with { RootSymbol = "ES" }],
            ["YM"] = [IctTestData.Feature("E", IctFeatureType.SwingHigh, IctDirection.Bearish, 100, 0) with { RootSymbol = "YM" }, IctTestData.Feature("F", IctFeatureType.SwingHigh, IctDirection.Bearish, 101, 1) with { RootSymbol = "YM" }],
        };
        var result = new SmtDetector().Detect(bars, swings, IctTestData.Config);
        result.Features.Should().BeEmpty(); result.Warnings.Should().Contain(value => value.Code == IctWarningCode.MarketDataGap);
    }

    [Fact]
    public void MinimumTradeModelGatesEligibleScenario()
    {
        var bars = IctTestData.Bars((100, 102, 99, 101), (101, 104, 100, 103), (103, 105, 102, 104));
        var features = new[]
        {
            IctTestData.Feature("S", IctFeatureType.LiquiditySweep, IctDirection.Bullish, 99, 1),
            IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 103, 2),
            IctTestData.Feature("M", IctFeatureType.MarketStructureShift, IctDirection.Bullish, 102, 2),
            IctTestData.Feature("F", IctFeatureType.FairValueGap, IctDirection.Bullish, 101.5m, 2, low: 101, high: 102),
            IctTestData.Feature("L", IctFeatureType.SwingLow, IctDirection.Bullish, 98, 0),
            IctTestData.Feature("H", IctFeatureType.SwingHigh, IctDirection.Bearish, 110, 0),
        };
        var result = new IctScenarioEngine(new IctModelMatcher()).Evaluate("NQ", bars, features,
            IctTestData.Config with { MinimumScenarioScore = 8 });
        result.Should().Contain(value => value.State == IctScenarioState.Eligible && value.Score >= 8);
        result.SelectMany(value => value.Factors).Should().Contain(value => value.RuleCode == "BULLISH_MSS"
            && value.EvidenceFeatureKeys.Contains("M"));
    }

    [Fact]
    public void SweepAndDisplacementWithoutMssRemainsWatching()
    {
        var bars = IctTestData.Bars((100, 102, 99, 101), (101, 104, 100, 103));
        var features = new[] { IctTestData.Feature("S", IctFeatureType.LiquiditySweep, IctDirection.Bullish, 99, 1),
            IctTestData.Feature("D", IctFeatureType.Displacement, IctDirection.Bullish, 103, 2),
            IctTestData.Feature("F", IctFeatureType.FairValueGap, IctDirection.Bullish, 101.5m, 2, low: 101, high: 102) };
        new IctScenarioEngine(new IctModelMatcher()).Evaluate("NQ", bars, features, IctTestData.Config)
            .Should().OnlyContain(value => value.State == IctScenarioState.Watching
                || value.State == IctScenarioState.NoTrade);
    }

    [Fact]
    public void SameBarTargetAndInvalidationIsAmbiguous()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 111, 89, 100));
        var scenario = new IctDetectedScenario("X", "NQ", bars[0].CloseTimeUtc,
            IctScenarioType.BullishReversal, IctDirection.Bullish, 10, 99m, 101m, 90m,
            IctScenarioState.Eligible, "SCENARIO-v1", "TEST", "LOW", null, [], [(110m, "T")], []);
        var outcome = new IctScenarioOutcomeEvaluator().Evaluate(bars, [scenario], 10).Single();
        outcome.Status.Should().Be(IctScenarioOutcomeStatus.Ambiguous);
        outcome.FirstTargetHitAtUtc.Should().Be(outcome.InvalidationHitAtUtc);
    }

    [Fact]
    public void NeverTouchedEntryZoneIsNotTriggered()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (105, 106, 104, 105));
        var scenario = new IctDetectedScenario("X", "NQ", bars[0].CloseTimeUtc,
            IctScenarioType.BullishReversal, IctDirection.Bullish, 10, 95m, 96m, 90m,
            IctScenarioState.Eligible, "SCENARIO-v1", "TEST", "LOW", null, [], [(110m, "T")], []);
        new IctScenarioOutcomeEvaluator().Evaluate(bars, [scenario], 10).Single().Status
            .Should().Be(IctScenarioOutcomeStatus.NotTriggered);
    }
}

public sealed class IctHashAndLookAheadTests
{
    [Fact]
    public void IdenticalEffectiveInputHasIdenticalHashes()
    {
        var bars = new Dictionary<string, IReadOnlyList<IctAnalysisBar>> { ["NQ"] = IctTestData.Bars((100, 101, 99, 100)) };
        var request = new IctAnalysisRequest("NQ", bars["NQ"][0].OpenTimeUtc, bars["NQ"][0].CloseTimeUtc,
            MarketTimeframe.OneMinute, "ict-v1");
        var hasher = new IctInputHasher();
        hasher.Hash(bars, request, IctTestData.Config).Should().Be(hasher.Hash(bars, request, IctTestData.Config));
    }

    [Fact]
    public void ProviderRevisionTimestampChangesMarketAndAnalysisHashes()
    {
        var original = IctTestData.Bars((100, 101, 99, 100));
        var revised = original.Select(value => value with { ProviderUpdatedAt = value.ProviderUpdatedAt.AddSeconds(1) }).ToArray();
        var request = new IctAnalysisRequest("NQ", original[0].OpenTimeUtc, original[0].CloseTimeUtc,
            MarketTimeframe.OneMinute, "ict-v1");
        var hasher = new IctInputHasher();
        var first = hasher.Hash(new Dictionary<string, IReadOnlyList<IctAnalysisBar>> { ["NQ"] = original }, request, IctTestData.Config);
        var second = hasher.Hash(new Dictionary<string, IReadOnlyList<IctAnalysisBar>> { ["NQ"] = revised }, request, IctTestData.Config);
        first.MarketDataHash.Should().NotBe(second.MarketDataHash); first.AnalysisHash.Should().NotBe(second.AnalysisHash);
    }

    [Fact]
    public void ConfigurationChangeChangesOnlyAnalysisHash()
    {
        var bars = new Dictionary<string, IReadOnlyList<IctAnalysisBar>> { ["NQ"] = IctTestData.Bars((100, 101, 99, 100)) };
        var request = new IctAnalysisRequest("NQ", bars["NQ"][0].OpenTimeUtc, bars["NQ"][0].CloseTimeUtc,
            MarketTimeframe.OneMinute, "ict-v1");
        var hasher = new IctInputHasher(); var first = hasher.Hash(bars, request, IctTestData.Config);
        var second = hasher.Hash(bars, request, IctTestData.Config with { LiquidityToleranceTicks = 3 });
        first.MarketDataHash.Should().Be(second.MarketDataHash); first.AnalysisHash.Should().NotBe(second.AnalysisHash);
    }

    [Fact]
    public void ReplayPrefixCannotSeeFutureConfirmedSwing()
    {
        var bars = IctTestData.Bars((10, 11, 9, 10), (10, 12, 9, 11), (11, 15, 10, 14),
            (14, 14, 10, 11), (11, 13, 9, 10));
        var detector = new SwingDetector();
        detector.Detect(bars.Take(4).ToArray(), IctTestData.Config).Should().BeEmpty();
        detector.Detect(bars, IctTestData.Config).Single().ConfirmedAtUtc.Should().Be(bars[4].CloseTimeUtc);
    }
}
