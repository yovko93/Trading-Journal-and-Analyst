using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class IctSwingAndAtrTests
{
    [Fact]
    public void StrictPivotConfirmsOnlyAfterRightBarsClose()
    {
        var bars = IctTestData.Bars((10, 11, 9, 10), (10, 12, 9, 11), (11, 15, 10, 14),
            (14, 14, 10, 11), (11, 13, 9, 10));
        var feature = new SwingDetector().Detect(bars, IctTestData.Config).Single(value => value.FeatureType == IctFeatureType.SwingHigh);
        feature.DetectedAtUtc.Should().Be(bars[2].CloseTimeUtc);
        feature.ConfirmedAtUtc.Should().Be(bars[4].CloseTimeUtc);
        feature.Price.Should().Be(15m);
    }

    [Fact]
    public void EqualNeighboringHighRejectsStrictSwing()
    {
        var bars = IctTestData.Bars((10, 11, 9, 10), (10, 15, 9, 11), (11, 15, 10, 14),
            (14, 14, 10, 11), (11, 13, 9, 10));
        new SwingDetector().Detect(bars, IctTestData.Config)
            .Should().NotContain(value => value.FeatureType == IctFeatureType.SwingHigh && value.DetectedAtUtc == bars[2].CloseTimeUtc);
    }

    [Fact]
    public void InsufficientRightBarsDoNotExposeVisualPivot()
    {
        var bars = IctTestData.Bars((10, 11, 9, 10), (10, 12, 9, 11), (11, 15, 10, 14), (14, 14, 10, 11));
        new SwingDetector().Detect(bars, IctTestData.Config)
            .Should().NotContain(value => value.DetectedAtUtc == bars[2].CloseTimeUtc);
    }

    [Fact]
    public void SwingDoesNotCrossContractBoundary()
    {
        var bars = IctTestData.Bars((10, 11, 9, 10), (10, 12, 9, 11), (11, 15, 10, 14),
            (14, 14, 10, 11), (11, 13, 9, 10));
        bars[3] = bars[3] with { FuturesContractId = Guid.NewGuid(), ContractSymbol = "NQZ6", IsFirstBarAfterRoll = true };
        new SwingDetector().Detect(bars, IctTestData.Config).Should().BeEmpty();
    }

    [Fact]
    public void WilderAtrUsesTrueRangeAndRecursiveSmoothing()
    {
        var bars = IctTestData.Bars((10, 12, 9, 11), (11, 13, 10, 12), (15, 16, 14, 15), (15, 17, 13, 16));
        var atr = new WilderAtrCalculator().Calculate(bars, 3);
        atr[0].Should().BeNull(); atr[1].Should().BeNull(); atr[2].Should().Be(10m / 3m);
        atr[3].Should().Be(((10m / 3m) * 2m + 4m) / 3m);
    }

    [Fact]
    public void AtrRestartsAtContractBoundary()
    {
        var bars = IctTestData.Bars((10, 12, 9, 11), (11, 13, 10, 12), (15, 16, 14, 15),
            (15, 17, 13, 16), (16, 18, 15, 17));
        bars[2] = bars[2] with { FuturesContractId = Guid.NewGuid(), ContractSymbol = "NQZ6" };
        bars[3] = bars[3] with { FuturesContractId = bars[2].FuturesContractId, ContractSymbol = "NQZ6" };
        bars[4] = bars[4] with { FuturesContractId = bars[2].FuturesContractId, ContractSymbol = "NQZ6" };
        var atr = new WilderAtrCalculator().Calculate(bars, 2);
        atr[2].Should().BeNull(); atr[3].Should().NotBeNull();
    }
}

public sealed class IctLiquidityAndSweepTests
{
    [Fact]
    public void EqualHighsClusterWithinTickTolerance()
    {
        var first = IctTestData.Feature("H1", IctFeatureType.SwingHigh, IctDirection.Bearish, 100m, 1);
        var second = IctTestData.Feature("H2", IctFeatureType.SwingHigh, IctDirection.Bearish, 100.25m, 5);
        var result = new LiquidityDetector().Detect([first, second], 0.25m, IctTestData.Config);
        result.Features.Should().ContainSingle(value => value.FeatureType == IctFeatureType.EqualHighs);
        result.Pools.Should().Contain(value => value.Type == LiquidityType.EqualHighs && value.TouchCount == 2);
    }

    [Fact]
    public void EqualHighsOutsideToleranceRemainSeparatePools()
    {
        var first = IctTestData.Feature("H1", IctFeatureType.SwingHigh, IctDirection.Bearish, 100m, 1);
        var second = IctTestData.Feature("H2", IctFeatureType.SwingHigh, IctDirection.Bearish, 101m, 5);
        var result = new LiquidityDetector().Detect([first, second], 0.25m, IctTestData.Config);
        result.Features.Should().BeEmpty(); result.Pools.Should().HaveCount(2);
    }

    [Fact]
    public void WickAboveAndCloseBelowConfirmsBearishSweep()
    {
        var bars = IctTestData.Bars((99, 100, 98, 99), (100, 101, 99, 99.75m), (99.75m, 100, 98, 99));
        var pool = new IctDetectedLiquidityPool("P", "S", "NQ", LiquidityType.SwingHigh,
            IctDirection.Bearish, 100m, bars[0].CloseTimeUtc, null, 1);
        var result = new LiquiditySweepDetector().Detect(bars, [pool], 0.25m, IctTestData.Config);
        result.Features.Should().ContainSingle(value => value.FeatureType == IctFeatureType.LiquiditySweep
            && value.Direction == IctDirection.Bearish);
        result.Pools.Single().SweptAtUtc.Should().NotBeNull();
    }

    [Fact]
    public void BreakoutAcceptanceIsNotSweep()
    {
        var bars = IctTestData.Bars((99, 100, 98, 99), (100, 102, 99, 101.5m), (101, 103, 100, 102));
        var pool = new IctDetectedLiquidityPool("P", "S", "NQ", LiquidityType.SwingHigh,
            IctDirection.Bearish, 100m, bars[0].CloseTimeUtc, null, 1);
        new LiquiditySweepDetector().Detect(bars, [pool], 0.25m, IctTestData.Config).Features.Should().BeEmpty();
    }

    [Fact]
    public void GapBarCannotConfirmSweep()
    {
        var bars = IctTestData.Bars((99, 100, 98, 99), (100, 101, 99, 99.75m));
        bars[1] = bars[1] with { HasGapBefore = true };
        var pool = new IctDetectedLiquidityPool("P", "S", "NQ", LiquidityType.SwingHigh,
            IctDirection.Bearish, 100m, bars[0].CloseTimeUtc, null, 1);
        new LiquiditySweepDetector().Detect(bars, [pool], 0.25m, IctTestData.Config).Features.Should().BeEmpty();
    }
}

public sealed class IctDisplacementAndFvgTests
{
    [Fact]
    public void BullishDisplacementRequiresBodyRangeAndCloseLocation()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 101, 99, 100),
            (100, 105, 99.5m, 104.75m));
        var config = IctTestData.Config with { AtrPeriod = 2, DisplacementBodyAtrMultiplier = 1m,
            DisplacementRangeAtrMultiplier = 1.2m };
        var value = new DisplacementDetector(new WilderAtrCalculator()).Detect(bars, .25m, config).Single();
        value.Direction.Should().Be(IctDirection.Bullish);
        value.Evidence.Should().ContainKey("closeLocation");
    }

    [Fact]
    public void LargeRangeWithMiddleCloseIsNotDisplacement()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 101, 99, 100), (100, 106, 98, 102));
        var config = IctTestData.Config with { AtrPeriod = 2 };
        new DisplacementDetector(new WilderAtrCalculator()).Detect(bars, .25m, config).Should().BeEmpty();
    }

    [Fact]
    public void BullishThreeCandleGapPersistsBoundsAndMidpoint()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 105, 99, 104), (103, 106, 102, 105));
        var value = new FairValueGapDetector().Detect(bars, [], .25m, IctTestData.Config).Single();
        value.Direction.Should().Be(IctDirection.Bullish); value.PriceLow.Should().Be(101m);
        value.PriceHigh.Should().Be(102m); value.Price.Should().Be(101.5m);
        value.BarEvidence.Should().HaveCount(3);
    }

    [Fact]
    public void MinimumGapTicksAreEnforced()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 105, 99, 104), (101.25m, 106, 101.25m, 105));
        var config = IctTestData.Config with { MinimumFvgTicks = 2 };
        new FairValueGapDetector().Detect(bars, [], .25m, config).Should().BeEmpty();
    }

    [Fact]
    public void FvgDoesNotCrossRollover()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 105, 99, 104), (103, 106, 102, 105));
        bars[2] = bars[2] with { FuturesContractId = Guid.NewGuid(), ContractSymbol = "NQZ6", IsFirstBarAfterRoll = true };
        new FairValueGapDetector().Detect(bars, [], .25m, IctTestData.Config).Should().BeEmpty();
    }

    [Fact]
    public void CloseThroughCreatesLinkedInverseFvg()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 105, 99, 104), (103, 106, 102, 105),
            (102, 103, 100, 100.5m));
        var values = new FairValueGapDetector().Detect(bars, [], .25m, IctTestData.Config);
        values.Should().Contain(value => value.FeatureType == IctFeatureType.FairValueGap
            && value.State == IctFeatureState.Invalidated);
        values.Should().ContainSingle(value => value.FeatureType == IctFeatureType.InverseFairValueGap
            && value.Direction == IctDirection.Bearish && value.SourceFeatures.Count == 1);
    }

    [Fact]
    public void WickOnlyDoesNotCreateInverseFvg()
    {
        var bars = IctTestData.Bars((100, 101, 99, 100), (100, 105, 99, 104), (103, 106, 102, 105),
            (102, 103, 100, 102));
        new FairValueGapDetector().Detect(bars, [], .25m, IctTestData.Config)
            .Should().NotContain(value => value.FeatureType == IctFeatureType.InverseFairValueGap);
    }
}

internal static class IctTestData
{
    internal static readonly IctEngineConfiguration Config = new();
    private static readonly DateTimeOffset Start = new(2026, 8, 20, 13, 0, 0, TimeSpan.Zero);

    internal static IctAnalysisBar[] Bars(params (decimal Open, decimal High, decimal Low, decimal Close)[] values)
    {
        var product = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var contract = Guid.Parse("20000000-0000-0000-0000-000000000001");
        return values.Select((value, index) => new IctAnalysisBar(Guid.NewGuid(), product, contract,
            "NQ", "NQU6", MarketTimeframe.OneMinute, Start.AddMinutes(index), Start.AddMinutes(index + 1),
            value.Open, value.High, value.Low, value.Close, 100 + index,
            MarketDataQualityStatus.Valid, Start.AddMinutes(index + 1))).ToArray();
    }

    internal static IctDetectedFeature Feature(string key, IctFeatureType type, IctDirection direction,
        decimal price, int minute, MarketTimeframe timeframe = MarketTimeframe.OneMinute,
        decimal? low = null, decimal? high = null, IctFeatureState state = IctFeatureState.Confirmed)
    {
        var at = Start.AddMinutes(minute);
        return new(key, "NQ", "NQU6", type, timeframe, direction, at, at, null, price,
            low ?? price, high ?? price, state, null, type.ToString().ToUpperInvariant(), $"{type}-v1",
            new Dictionary<string, object?>(), [], []);
    }
}
