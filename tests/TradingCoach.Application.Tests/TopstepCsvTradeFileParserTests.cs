using System.Text;
using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.Importing;

namespace TradingCoach.Application.Tests;

public sealed class TopstepCsvTradeFileParserTests
{
    private readonly TopstepCsvTradeFileParser _parser = new(new FuturesInstrumentNormalizer());

    [Fact]
    public async Task ParsesLongAndShortTradesIntoEntryAndExitExecutions()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Topstep", "trades-export.csv");
        await using var stream = File.OpenRead(path);

        var result = await _parser.ParseAsync(stream, new(null), CancellationToken.None);

        result.IsFatal.Should().BeFalse();
        result.TotalRows.Should().Be(2);
        result.Errors.Should().BeEmpty();
        result.Rows.Should().HaveCount(4);
        var longEntry = result.Rows.Single(row => row.ExternalExecutionId == "topstep-1:entry");
        var longExit = result.Rows.Single(row => row.ExternalExecutionId == "topstep-1:exit");
        longEntry.Side.Should().Be(ExecutionSide.Buy);
        longEntry.ExecutedAt.Should().Be(new DateTimeOffset(2026, 7, 10, 7, 0, 0, TimeSpan.Zero));
        longEntry.Instrument.Should().Be("MNQ");
        longEntry.ContractSymbol.Should().Be("MNQU6");
        longEntry.Commission.Should().Be(0m);
        longExit.Side.Should().Be(ExecutionSide.Sell);
        longExit.Commission.Should().Be(0.5m);
        longExit.Fees.Should().Be(0.72m);
        result.Rows.Single(row => row.ExternalExecutionId == "topstep-2:entry").Side
            .Should().Be(ExecutionSide.Sell);
        result.Rows.Single(row => row.ExternalExecutionId == "topstep-2:exit").Side
            .Should().Be(ExecutionSide.Buy);
    }

    [Fact]
    public async Task MissingTopstepColumnIsFatalAndNamesTheSource()
    {
        var result = await ParseAsync(
            "Id,ContractName,EnteredAt,ExitedAt,EntryPrice,ExitPrice,Fees,PnL,Size,Type\n"
            + "1,MNQU6,07/10/2026 10:00:00 +03:00,07/10/2026 10:01:00 +03:00,100,101,0.72,2,1,Long");

        result.IsFatal.Should().BeTrue();
        result.FatalError.Should().Contain("Topstep").And.Contain("commissions");
    }

    [Fact]
    public async Task InvalidDirectionIsARowError()
    {
        var result = await ParseAsync(StandardRow(direction: "Flat"));

        result.IsFatal.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_DIRECTION");
    }

    [Fact]
    public async Task ExitBeforeEntryIsARowError()
    {
        var result = await ParseAsync(StandardRow(
            enteredAt: "07/10/2026 10:02:00 +03:00",
            exitedAt: "07/10/2026 10:01:00 +03:00"));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("INVALID_TRADE_CHRONOLOGY");
    }

    private async Task<BrokerFileParseResult> ParseAsync(string csv)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return await _parser.ParseAsync(stream, new(null), CancellationToken.None);
    }

    private static string StandardRow(
        string direction = "Long",
        string enteredAt = "07/10/2026 10:00:00 +03:00",
        string exitedAt = "07/10/2026 10:01:00 +03:00") =>
        "Id,ContractName,EnteredAt,ExitedAt,EntryPrice,ExitPrice,Fees,PnL,Size,Type,Commissions\n"
        + $"1,MNQU6,{enteredAt},{exitedAt},100,101,0.72,2,1,{direction},0.50";
}
