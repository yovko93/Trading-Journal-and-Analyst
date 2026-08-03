using System.Text;
using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Infrastructure.Importing;

namespace TradingCoach.Application.Tests;

public sealed class TradovateCsvTradeFileParserTests
{
    private readonly TradovateCsvTradeFileParser _parser =
        new(new FuturesInstrumentNormalizer());

    [Fact]
    public async Task ParsesStandardTradovateFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Tradovate", "standard-executions.csv");
        await using var stream = File.OpenRead(path);

        var result = await _parser.ParseAsync(stream, new("America/New_York"), CancellationToken.None);

        result.IsFatal.Should().BeFalse();
        result.Rows.Should().HaveCount(2);
        result.Rows[0].ContractSymbol.Should().Be("NQU6");
        result.Rows[0].ExecutedAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task ParsesPerformanceExportAndReconstructsUniqueFills()
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "Fixtures",
            "Tradovate",
            "performance-matched-fills.csv");
        await using var stream = File.OpenRead(path);

        var result = await _parser.ParseAsync(stream, new("America/New_York"), CancellationToken.None);

        result.IsFatal.Should().BeFalse();
        result.TotalRows.Should().Be(3);
        result.Errors.Should().BeEmpty();
        result.Rows.Should().HaveCount(5);
        var repeatedBuy = result.Rows.Single(row => row.ExternalExecutionId == "buy-1");
        repeatedBuy.Side.Should().Be(TradingCoach.Domain.Enums.ExecutionSide.Buy);
        repeatedBuy.Quantity.Should().Be(3m);
        repeatedBuy.Price.Should().Be(100m);
        repeatedBuy.Instrument.Should().Be("MNQ");
        repeatedBuy.ContractSymbol.Should().Be("MNQU6");
        repeatedBuy.ExecutedAt.Should().Be(
            new DateTimeOffset(2026, 7, 28, 14, 0, 0, TimeSpan.Zero));
        result.Rows.Single(row => row.ExternalExecutionId == "sell-3").ExecutedAt
            .Should().BeBefore(result.Rows.Single(row => row.ExternalExecutionId == "buy-2").ExecutedAt);
    }

    [Fact]
    public async Task PerformanceExportWithNaiveTimestampsRequiresSourceTimeZone()
    {
        var csv = "symbol,buyFillId,sellFillId,qty,buyPrice,sellPrice,boughtTimestamp,soldTimestamp\n"
            + "MNQU6,b-1,s-1,1,100,101,07/28/2026 10:00:00,07/28/2026 10:01:00";

        var result = await ParseAsync(csv, null);

        result.IsFatal.Should().BeFalse();
        result.Rows.Should().BeEmpty();
        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("SOURCE_TIME_ZONE_REQUIRED");
    }

    [Fact]
    public async Task PerformanceExportRejectsConflictingRepeatedFillIdentity()
    {
        var csv = "symbol,buyFillId,sellFillId,qty,buyPrice,sellPrice,boughtTimestamp,soldTimestamp\n"
            + "MNQU6,b-1,s-1,1,100,101,07/28/2026 10:00:00,07/28/2026 10:01:00\n"
            + "MNQU6,b-1,s-2,1,102,103,07/28/2026 10:00:00,07/28/2026 10:02:00";

        var result = await ParseAsync(csv);

        result.IsFatal.Should().BeTrue();
        result.FatalError.Should().Contain("b-1").And.Contain("conflicting");
    }

    [Fact]
    public async Task HeaderMatchingIsCaseInsensitive()
    {
        var result = await ParseAsync(
            "SYMBOL,SIDE,QTY,PRICE,TIMESTAMP\nNQ,BUY,1,100,2026-07-31T13:30:00Z");

        result.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task HeaderMatchingIgnoresWhitespaceAndPunctuation()
    {
        var result = await ParseAsync(
            " Root Symbol , Buy / Sell , Filled Qty , Fill-Price , Execution.Time \nNQ,B,1,100,2026-07-31T13:30:00Z");

        result.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task SupportsDocumentedAliases()
    {
        var result = await ParseAsync(
            "Product,Action,Size,Execution Price,Fill Time,Exec Id,Order Number,Broker Commission,Exchange Fees\nES,S,2,6400.25,2026-07-31T13:30:00Z,e-1,o-1,1.2,0.3");

        result.Rows.Should().ContainSingle();
        result.Rows[0].ExternalExecutionId.Should().Be("e-1");
        result.Rows[0].ExternalOrderId.Should().Be("o-1");
    }

    [Theory]
    [InlineData("Buy", "Buy")]
    [InlineData("B", "Buy")]
    [InlineData("Long", "Buy")]
    [InlineData("Sell", "Sell")]
    [InlineData("S", "Sell")]
    [InlineData("Short", "Sell")]
    public async Task NormalizesSupportedSideAliases(string value, string expected)
    {
        var result = await ParseAsync(StandardRow(side: value));

        result.Rows[0].Side.ToString().Should().Be(expected);
    }

    [Fact]
    public async Task InvalidSideIsARowError()
    {
        var result = await ParseAsync(StandardRow(side: "Hold"));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_SIDE");
    }

    [Fact]
    public async Task InvalidQuantityIsARowError()
    {
        var result = await ParseAsync(StandardRow(quantity: "0"));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_QUANTITY");
    }

    [Fact]
    public async Task InvalidPriceIsARowError()
    {
        var result = await ParseAsync(StandardRow(price: "-1"));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_PRICE");
    }

    [Fact]
    public async Task NegativeCommissionIsARowError()
    {
        var result = await ParseAsync(StandardRow(commission: "-0.01"));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_COMMISSION");
    }

    [Fact]
    public async Task MissingRequiredColumnIsFatal()
    {
        var result = await ParseAsync("Symbol,Side,Qty,Price\nNQ,Buy,1,100");

        result.IsFatal.Should().BeTrue();
        result.FatalError.Should().Contain("timestamp");
    }

    [Fact]
    public async Task MalformedCsvRowIsReported()
    {
        var csv = "Symbol,Side,Qty,Price,Timestamp\nNQ,Buy,1,100,2026-07-31T13:30:00Z\nNQ,\"bad\"tail,1,100,2026-07-31T13:31:00Z";

        var result = await ParseAsync(csv);

        result.Rows.Should().ContainSingle();
        (result.Errors.Count > 0 || result.IsFatal).Should().BeTrue();
    }

    [Fact]
    public async Task TimestampWithOffsetIsConvertedToUtc()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-07-31T09:30:00-04:00"));

        result.Rows[0].ExecutedAt.Should().Be(new DateTimeOffset(2026, 7, 31, 13, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task UtcTimestampRemainsUtc()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-07-31T13:30:00Z"));

        result.Rows[0].ExecutedAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task NaiveTimestampUsesProvidedTimeZone()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-07-31 09:30:00"), "America/New_York");

        result.Rows[0].ExecutedAt.Should().Be(new DateTimeOffset(2026, 7, 31, 13, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task NaiveTimestampWithoutTimeZoneFailsRow()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-07-31 09:30:00"), null);

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("SOURCE_TIME_ZONE_REQUIRED");
    }

    [Fact]
    public async Task AmbiguousDaylightSavingTimestampFailsRow()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-11-01 01:30:00"), "America/New_York");

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("AMBIGUOUS_DST_TIMESTAMP");
    }

    [Fact]
    public async Task InvalidTimeZoneFailsRow()
    {
        var result = await ParseAsync(StandardRow(timestamp: "2026-07-31 09:30:00"), "Invalid/Zone");

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_SOURCE_TIME_ZONE");
    }

    [Fact]
    public async Task EmptyOptionalCostsDefaultToZero()
    {
        var result = await ParseAsync(StandardRow(commission: string.Empty, fees: string.Empty));

        result.Rows[0].Commission.Should().Be(0m);
        result.Rows[0].Fees.Should().Be(0m);
    }

    [Fact]
    public async Task UnknownInstrumentIsPreserved()
    {
        var result = await ParseAsync(StandardRow(symbol: "RTYU6"));

        result.Rows.Should().ContainSingle();
        result.Rows[0].Instrument.Should().Be("RTY");
        result.Rows[0].ContractSymbol.Should().Be("RTYU6");
    }

    [Fact]
    public async Task InvalidRowDoesNotDiscardValidRows()
    {
        var csv = StandardRow() + "\nNQ,Nope,1,100,2026-07-31T13:31:00Z,,";

        var result = await ParseAsync(csv);

        result.Rows.Should().ContainSingle();
        result.Errors.Should().ContainSingle();
    }

    private async Task<BrokerFileParseResult> ParseAsync(string csv, string? timeZoneId = "America/New_York")
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return await _parser.ParseAsync(stream, new(timeZoneId), CancellationToken.None);
    }

    private static string StandardRow(
        string symbol = "NQ",
        string side = "Buy",
        string quantity = "1",
        string price = "100",
        string timestamp = "2026-07-31T13:30:00Z",
        string commission = "1.25",
        string fees = "0.35") =>
        $"Symbol,Side,Qty,Price,Timestamp,Commission,Fees\n{symbol},{side},{quantity},{price},{timestamp},{commission},{fees}";
}
