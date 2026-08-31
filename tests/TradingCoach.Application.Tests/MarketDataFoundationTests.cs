using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;
using TradingCoach.Infrastructure.Importing;

namespace TradingCoach.Application.Tests;

public sealed class MarketDataProductSpecificationTests
{
    [Theory]
    [InlineData("NQ", "0.25", "5", "20")]
    [InlineData("ES", "0.25", "12.50", "50")]
    [InlineData("YM", "1", "5", "5")]
    public void CanonicalProductsUseExpectedDecimalSpecifications(string root, string tick,
        string tickValue, string pointValue)
    {
        var value = CanonicalFuturesProductCatalog.Find(root)!;
        value.TickSize.Should().Be(decimal.Parse(tick, System.Globalization.CultureInfo.InvariantCulture));
        value.TickValue.Should().Be(decimal.Parse(tickValue, System.Globalization.CultureInfo.InvariantCulture));
        value.PointValue.Should().Be(decimal.Parse(pointValue, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("NQ", "20")]
    [InlineData("ES", "50")]
    [InlineData("YM", "5")]
    [InlineData("MNQ", "2")]
    public void ExistingJournalProviderRemainsConsistent(string root, string expected)
    {
        new FuturesContractSpecificationProvider().GetSpecification(root)!.UsdPerPoint
            .Should().Be(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }
}

public sealed class CmeFuturesSymbolParserTests
{
    private readonly CmeFuturesSymbolParser _parser = new();

    [Theory]
    [InlineData("NQH6", "NQ", "H", 3, 2026)]
    [InlineData("NQM6", "NQ", "M", 6, 2026)]
    [InlineData("NQU6", "NQ", "U", 9, 2026)]
    [InlineData("NQZ6", "NQ", "Z", 12, 2026)]
    [InlineData("ESH6", "ES", "H", 3, 2026)]
    [InlineData("ESU6", "ES", "U", 9, 2026)]
    [InlineData("YMU6", "YM", "U", 9, 2026)]
    [InlineData("/nqh26", "NQ", "H", 3, 2026)]
    public void ParsesCanonicalSymbols(string symbol, string root, string code, int month, int year)
    {
        var value = _parser.Parse(symbol, 2026);
        value.RootSymbol.Should().Be(root); value.MonthCode.Should().Be(code);
        value.MonthNumber.Should().Be(month); value.Year.Should().Be(year);
    }

    [Theory]
    [InlineData("F", 1)] [InlineData("G", 2)] [InlineData("H", 3)] [InlineData("J", 4)]
    [InlineData("K", 5)] [InlineData("M", 6)] [InlineData("N", 7)] [InlineData("Q", 8)]
    [InlineData("U", 9)] [InlineData("V", 10)] [InlineData("X", 11)] [InlineData("Z", 12)]
    public void SupportsEveryCmeMonthCode(string code, int month) =>
        _parser.Parse($"NQ{code}6", 2026).MonthNumber.Should().Be(month);

    [Fact] public void ResolvesOneDigitYearAgainstReferenceDeterministically() =>
        _parser.Parse("NQH6", 2035).Year.Should().Be(2036);
    [Theory]
    [InlineData("RTYH6")] [InlineData("NQY6")] [InlineData("NQH123")] [InlineData("NQ")]
    public void RejectsUnsupportedOrAmbiguousSymbols(string symbol) =>
        FluentActions.Invoking(() => _parser.Parse(symbol, 2026)).Should().Throw<DomainValidationException>();
}

public sealed class MarketBarAggregatorTests
{
    private readonly MarketBarAggregator _aggregator = new();

    [Theory]
    [InlineData(MarketTimeframe.TwoMinutes, 30)]
    [InlineData(MarketTimeframe.FiveMinutes, 12)]
    [InlineData(MarketTimeframe.FifteenMinutes, 4)]
    [InlineData(MarketTimeframe.OneHour, 1)]
    public void AggregatesOneMinuteBarsDeterministically(MarketTimeframe target, int expected)
    {
        var source = Bars(60);
        var result = _aggregator.Aggregate(source, target, new(CandleAlignmentProfile.ProviderUtc));
        result.Should().HaveCount(expected);
        result[0].Open.Should().Be(source[0].Open); result[0].Close.Should().Be(source[(int)target / 60 - 1].Close);
        result[0].High.Should().Be(source.Take((int)target / 60).Max(value => value.High));
        result[0].Low.Should().Be(source.Take((int)target / 60).Min(value => value.Low));
        result[0].Volume.Should().Be(source.Take((int)target / 60).Sum(value => value.Volume));
    }

    [Fact]
    public void FourHourBarsUseExplicitNewYorkAlignment()
    {
        var source = Bars(240, new(2026, 8, 20, 4, 0, 0, TimeSpan.Zero));
        var result = _aggregator.Aggregate(source, MarketTimeframe.FourHours,
            new(CandleAlignmentProfile.NewYorkAnalytical));
        result.Should().ContainSingle(); result[0].AlignmentProfile.Should().Be("new-york-analytical");
        result[0].OpenTimeUtc.Should().Be(new DateTimeOffset(2026, 8, 20, 4, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void MissingSourceBarsMarkBucketIncomplete()
    {
        var source = Bars(5).Where((_, index) => index != 2).ToArray();
        _aggregator.Aggregate(source, MarketTimeframe.FiveMinutes,
            new(CandleAlignmentProfile.ProviderUtc)).Single().QualityStatus.Should().Be(MarketDataQualityStatus.Incomplete);
    }

    [Fact]
    public void DuplicateTimestampIsRejected()
    {
        var source = Bars(5).Append(Bars(5)[0]).ToArray();
        FluentActions.Invoking(() => _aggregator.Aggregate(source, MarketTimeframe.FiveMinutes,
            new(CandleAlignmentProfile.ProviderUtc))).Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void SmallerTargetIsRejected() =>
        FluentActions.Invoking(() => _aggregator.Aggregate(Bars(5), MarketTimeframe.OneSecond,
            new(CandleAlignmentProfile.ProviderUtc))).Should().Throw<DomainValidationException>();

    [Fact]
    public void DstFallbackAggregationIsDeterministic()
    {
        var source = Bars(180, new(2026, 11, 1, 4, 0, 0, TimeSpan.Zero));
        var first = _aggregator.Aggregate(source, MarketTimeframe.OneHour,
            new(CandleAlignmentProfile.NewYorkAnalytical));
        var second = _aggregator.Aggregate(source.Reverse().ToArray(), MarketTimeframe.OneHour,
            new(CandleAlignmentProfile.NewYorkAnalytical));
        first.Should().Equal(second);
    }

    internal static MarketBarValue[] Bars(int count, DateTimeOffset? start = null)
    {
        var product = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var contract = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var from = start ?? new DateTimeOffset(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);
        return Enumerable.Range(0, count).Select(index => new MarketBarValue(product, contract, "NQU6",
            MarketTimeframe.OneMinute, from.AddMinutes(index), from.AddMinutes(index + 1),
            100m + index, 101m + index, 99m + index, 100.25m + index, 10m + index)).ToArray();
    }
}

public sealed class MarketBarValidatorTests
{
    private readonly MarketBarValidator _validator = new();
    private static readonly DateTimeOffset Start = new(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);
    private static MarketBarRecord Bar(decimal open = 100m, decimal high = 101m, decimal low = 99m,
        decimal close = 100.25m, decimal volume = 10m, DateTimeOffset? end = null) =>
        new("NQU6", 1, Start, end ?? Start.AddMinutes(1), open, high, low, close, volume, Start);

    [Fact] public void AcceptsValidTickAlignedBar() => _validator.Validate(Bar(), 0.25m).Status.Should().Be(MarketDataQualityStatus.Valid);
    [Theory]
    [InlineData("high")] [InlineData("low")] [InlineData("volume")] [InlineData("price")]
    public void RejectsInvalidOhlcv(string kind)
    {
        var bar = kind switch { "high" => Bar(high: 99m), "low" => Bar(low: 101m),
            "volume" => Bar(volume: -1m), _ => Bar(open: 0m) };
        _validator.Validate(bar, 0.25m).Status.Should().Be(MarketDataQualityStatus.Invalid);
    }
    [Fact] public void RejectsInvalidTimestamp() => _validator.Validate(Bar(end: Start), 0.25m).ErrorCodes.Should().Contain("MARKET_DATA_INVALID_TIMESTAMP");
    [Fact] public void RejectsMisalignedNqPriceWithoutRounding() => _validator.Validate(Bar(open: 100.13m), 0.25m).ErrorCodes.Should().Contain("MARKET_DATA_TICK_MISALIGNED");
    [Fact] public void DecimalPrecisionAlignmentIsExact() => _validator.Validate(Bar(open: 100.125m, high: 100.250m, low: 100m, close: 100.125m), 0.125m).Status.Should().Be(MarketDataQualityStatus.Valid);
}
