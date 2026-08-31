using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.MarketData;
using Xunit.Abstractions;

namespace TradingCoach.Application.Tests;

public sealed class DatabentoRawProtocolTests
{
    [Fact]
    public void CramSha256ResponseMatchesKnownVector()
    {
        DatabentoRawAuthenticator.DeriveResponse("challenge-value", "db-test-key-ABCDE")
            .Should().Be("5ad4a70e786f0910acc41de37ce9f25781941f3dcbf6183299a952901524d57b-ABCDE");
    }

    [Fact]
    public async Task FragmentedDbnV3TradePreservesNanosecondsDecimalPriceAndTimestamps()
    {
        var tsEvent = 1_772_000_000_123_456_789UL;
        var tsRecv = tsEvent + 100;
        var tsOut = tsEvent + 200;
        var bytes = Metadata(3).Concat(Trade(42, tsEvent, tsRecv, tsOut,
            25_000_250_000_000L, 7, 91)).ToArray();
        await using var stream = new FragmentedReadStream(bytes, 3);
        var reader = PipeReader.Create(stream);

        var metadata = await DatabentoDbnDecoder.ReadMetadataAsync(reader, default);
        var events = await Read(DatabentoDbnDecoder.ReadRecordsAsync(reader, true,
            4096, new FakeClock(DateTimeOffset.FromUnixTimeSeconds(1_772_000_001)), default));

        metadata.Should().Be(new DbnMetadataHeader(3, 100, "GLBX.MDP3"));
        events.Should().ContainSingle();
        var trade = events.Single().Should().BeOfType<LiveGatewayTradeEvent>().Subject;
        trade.InstrumentId.Should().Be(42); trade.TsEvent.Value.Should().Be((long)tsEvent);
        trade.TsRecv.Value.Should().Be((long)tsRecv); trade.TsOut!.Value.Value.Should().Be((long)tsOut);
        trade.Price.Should().Be(25_000.25m); trade.Size.Should().Be(7m);
        trade.Sequence.Should().Be(91); trade.AggressorSide.Should().Be(TradingCoach.Domain.Enums.LiveAggressorSide.Buy);
    }

    [Fact]
    public async Task UnsupportedDbnVersionFailsPermanentlyBeforeRecordParsing()
    {
        await using var stream = new MemoryStream(Metadata(2));
        var action = () => DatabentoDbnDecoder.ReadMetadataAsync(PipeReader.Create(stream), default);
        var exception = (await action.Should().ThrowAsync<LiveMarketDataException>()).Which;
        exception.ErrorCode.Should().Be("LIVE_DBN_VERSION_UNSUPPORTED");
        exception.Reconnectable.Should().BeFalse();
    }

    [Fact]
    public void MappingUsesDbnV3FixedSymbolOffsets()
    {
        var record = new byte[176];
        Header(record, 44, DatabentoDbnDecoder.SymbolMappingRecordType, 77, 1000);
        Encoding.ASCII.GetBytes("NQ.FUT").CopyTo(record, 16);
        Encoding.ASCII.GetBytes("NQZ6").CopyTo(record, 87);
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(160, 8), 900);
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(168, 8), 2000);
        var header = DatabentoDbnDecoder.ParseHeader(record);

        var value = DatabentoDbnDecoder.DecodeRecord(record, header, false,
            DateTimeOffset.UnixEpoch).Should().BeOfType<LiveGatewaySymbolMappingEvent>().Subject;

        value.InputSymbol.Should().Be("NQ.FUT"); value.RawSymbol.Should().Be("NQZ6");
        value.InstrumentId.Should().Be(77); value.Start.Value.Should().Be(900);
    }

    [Fact]
    public void UnknownRecordTypeFailsClosed()
    {
        var record = new byte[16]; Header(record, 4, 0x99, 1, 1);
        var header = DatabentoDbnDecoder.ParseHeader(record);
        FluentActions.Invoking(() => DatabentoDbnDecoder.DecodeRecord(record, header,
            false, DateTimeOffset.UnixEpoch)).Should().Throw<LiveMarketDataException>()
            .Which.ErrorCode.Should().Be("LIVE_DBN_RECORD_UNSUPPORTED");
    }

    [Fact]
    public async Task InvalidAndTruncatedRecordLengthsFailClosed()
    {
        var invalid = Metadata(3).Concat(new byte[16]).ToArray();
        invalid[108] = 3;
        await using var invalidStream = new MemoryStream(invalid);
        var invalidReader = PipeReader.Create(invalidStream);
        await DatabentoDbnDecoder.ReadMetadataAsync(invalidReader, default);
        var invalidAction = () => Read(DatabentoDbnDecoder.ReadRecordsAsync(invalidReader,
            true, 4096, new FakeClock(DateTimeOffset.UnixEpoch), default));
        (await invalidAction.Should().ThrowAsync<LiveMarketDataException>()).Which.ErrorCode
            .Should().Be("LIVE_PROTOCOL_VIOLATION");

        var truncated = Metadata(3).Concat(Trade(42, 100, 200, 300, 10_000_000_000, 1, 1)
            .Take(30)).ToArray();
        await using var truncatedStream = new MemoryStream(truncated);
        var truncatedReader = PipeReader.Create(truncatedStream);
        await DatabentoDbnDecoder.ReadMetadataAsync(truncatedReader, default);
        var truncatedAction = () => Read(DatabentoDbnDecoder.ReadRecordsAsync(truncatedReader,
            true, 4096, new FakeClock(DateTimeOffset.UnixEpoch), default));
        await truncatedAction.Should().ThrowAsync<EndOfStreamException>();
    }

    [Fact]
    public void SystemAndErrorRecordsAreMappedToSafeTypedEvents()
    {
        var system = SystemRecord(LiveGatewaySystemCode.ReplayCompleted, 100, 200);
        var systemHeader = DatabentoDbnDecoder.ParseHeader(system);
        DatabentoDbnDecoder.DecodeRecord(system, systemHeader, true, DateTimeOffset.UnixEpoch)
            .Should().BeOfType<LiveGatewaySystemEvent>().Which.Code
            .Should().Be(LiveGatewaySystemCode.ReplayCompleted);

        var error = ErrorRecord(8, 100, 200);
        var errorHeader = DatabentoDbnDecoder.ParseHeader(error);
        var decoded = DatabentoDbnDecoder.DecodeRecord(error, errorHeader, true,
            DateTimeOffset.UnixEpoch).Should().BeOfType<LiveGatewayErrorEvent>().Subject;
        decoded.Code.Should().Be(LiveGatewayErrorCode.ReplayDataAgedOut);
        decoded.SafeMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task FakeRawGatewayVerifiesAuthSubscriptionStartAndForcedDisconnect()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string? authRequest = null; string? subscription = null; string? start = null;
        var server = Task.Run(async () =>
        {
            using var accepted = await listener.AcceptTcpClientAsync();
            await using var stream = accepted.GetStream();
            await WriteAsync(stream, "lsg_version=1\ncram=fake-challenge\n");
            authRequest = await ReadLineAsync(stream);
            await WriteAsync(stream, "success=1|session_id=fake-session\n");
            subscription = await ReadLineAsync(stream);
            start = await ReadLineAsync(stream);
            var payload = Metadata(3).Concat(Mapping(42, "NQ.FUT", "NQZ6", true))
                .Concat(SystemRecord(LiveGatewaySystemCode.Heartbeat,
                    1_772_000_000_000_000_050, 1_772_000_000_000_000_060))
                .Concat(SystemRecord(LiveGatewaySystemCode.ReplayCompleted,
                    1_772_000_000_000_000_070, 1_772_000_000_000_000_080))
                .Concat(Trade(42, 1_772_000_000_000_000_000,
                1_772_000_000_000_000_100, 1_772_000_000_000_000_200,
                25_000_250_000_000, 1, 7)).ToArray();
            foreach (var fragment in payload.Chunk(5))
            { await stream.WriteAsync(fragment); await stream.FlushAsync(); }
            accepted.Client.Shutdown(SocketShutdown.Send);
        });
        var runtime = new LiveMarketDataRuntimeSettings
        {
            Enabled = true, TsOutEnabled = true, ConnectionTimeout = TimeSpan.FromSeconds(2),
            AuthenticationTimeout = TimeSpan.FromSeconds(2), MaximumRecordBytes = 4096,
        };
        var provider = new DatabentoLiveSettings
        { ApiKey = "db-test-key-ABCDE", Host = IPAddress.Loopback.ToString(), Port = port };
        var client = new DatabentoRawLiveClient(provider, runtime,
            new DatabentoRawAuthenticator(provider, runtime), new FakeClock(DateTimeOffset.UtcNow));

        await using var connection = await client.ConnectAsync(new(["NQ.FUT", "ES.FUT", "YM.FUT"]), default);
        var events = await Read(connection.ReadAllAsync(default));
        await server;

        connection.Info.Should().Be(new LiveGatewayConnectionInfo("fake-session", 3, "GLBX.MDP3", false));
        events.Should().HaveCount(4);
        events.OfType<LiveGatewaySymbolMappingEvent>().Should().ContainSingle();
        events.OfType<LiveGatewaySystemEvent>().Should()
            .ContainSingle(value => value.Code == LiveGatewaySystemCode.Heartbeat);
        events.OfType<LiveGatewaySystemEvent>().Should()
            .ContainSingle(value => value.Code == LiveGatewaySystemCode.ReplayCompleted);
        events.OfType<LiveGatewayTradeEvent>().Should().ContainSingle();
        authRequest.Should().Contain("dataset=GLBX.MDP3|encoding=dbn|ts_out=1")
            .And.NotContain("db-test-key-ABCDE");
        subscription.Should().Be("schema=trades|stype_in=parent|symbols=NQ.FUT,ES.FUT,YM.FUT");
        start.Should().Be("start_session=1");
    }

    [Fact]
    public async Task HistoricalReplayAndRawDbnProduceIdenticalCanonicalBarsAtAllLiveTimeframes()
    {
        var start = new DateTimeOffset(2026, 8, 27, 13, 0, 0, TimeSpan.Zero);
        var instruments = new[] { ("NQ", "NQU6", 11u, 25_000m, .25m),
            ("ES", "ESU6", 22u, 6_000m, .25m), ("YM", "YMU6", 33u, 45_000m, 1m) };
        var replayTrades = new List<LiveTradeEvent>();
        var raw = new List<byte>(Metadata(3));
        foreach (var instrument in instruments)
            raw.AddRange(Mapping(instrument.Item3, $"{instrument.Item1}.FUT", instrument.Item2, true));
        for (var minute = 0; minute < 60; minute++)
        foreach (var (root, contract, instrument, basis, tick) in instruments)
        {
            var open = basis + (minute % 7 - 3) * tick;
            var close = open + (minute % 2 == 0 ? tick * 2 : -tick);
            replayTrades.Add(LiveTrade(root, contract, instrument, start.AddMinutes(minute).AddSeconds(1),
                open, 2, (uint)(minute * 2 + 1)));
            replayTrades.Add(LiveTrade(root, contract, instrument, start.AddMinutes(minute).AddSeconds(40),
                close, 3, (uint)(minute * 2 + 2)));
        }
        foreach (var value in replayTrades.OrderBy(value => value.TsEvent.Value)
                     .ThenBy(value => value.InstrumentId))
            raw.AddRange(Trade(value.InstrumentId, (ulong)value.TsEvent.Value,
                (ulong)value.TsRecv.Value, (ulong)value.TsOut!.Value.Value,
                (long)(value.Price * DatabentoDbnDecoder.FixedPriceScale),
                (uint)value.Size, value.Sequence));

        await using var rawStream = new FragmentedReadStream(raw.ToArray(), 7);
        var reader = PipeReader.Create(rawStream);
        await DatabentoDbnDecoder.ReadMetadataAsync(reader, default);
        var rawEvents = await Read(DatabentoDbnDecoder.ReadRecordsAsync(reader, true, 4096,
            new FakeClock(start.AddHours(2)), default));
        var mappings = rawEvents.OfType<LiveGatewaySymbolMappingEvent>()
            .ToDictionary(value => value.InstrumentId, value => value.RawSymbol);
        var roots = instruments.ToDictionary(value => value.Item3, value => value.Item1);
        var rawTrades = rawEvents.OfType<LiveGatewayTradeEvent>().Select(value => new LiveTradeEvent
        {
            Provider = "Databento", RootSymbol = roots[value.InstrumentId],
            ContractSymbol = mappings[value.InstrumentId], InstrumentId = value.InstrumentId,
            PublisherId = value.PublisherId, TsEvent = value.TsEvent, TsRecv = value.TsRecv,
            TsOut = value.TsOut, LocalReceivedAt = value.LocalReceivedAt,
            Price = value.Price, Size = value.Size, Sequence = value.Sequence,
            AggressorSide = value.AggressorSide,
        }).ToArray();
        var historical = HistoricalBars(replayTrades);
        var replay = BuildLiveBars(replayTrades, start.AddHours(1));
        var rawBars = BuildLiveBars(rawTrades, start.AddHours(1));

        foreach (var root in new[] { "NQ", "ES", "YM" })
        foreach (var timeframe in new[] { MarketTimeframe.OneMinute, MarketTimeframe.TwoMinutes,
                     MarketTimeframe.FiveMinutes, MarketTimeframe.FifteenMinutes, MarketTimeframe.OneHour })
        {
            Canonical(Aggregate(historical, root, timeframe)).Should()
                .Equal(Canonical(Aggregate(replay, root, timeframe)));
            Canonical(Aggregate(rawBars, root, timeframe)).Should()
                .Equal(Canonical(Aggregate(replay, root, timeframe)));
        }
    }

    private static byte[] Metadata(byte version)
    {
        var bytes = new byte[108]; bytes[0] = (byte)'D'; bytes[1] = (byte)'B';
        bytes[2] = (byte)'N'; bytes[3] = version;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 100);
        Encoding.ASCII.GetBytes("GLBX.MDP3").CopyTo(bytes, 8);
        return bytes;
    }

    private static byte[] Trade(uint instrumentId, ulong tsEvent, ulong tsRecv, ulong tsOut,
        long price, uint size, uint sequence)
    {
        var record = new byte[56]; Header(record, 12, DatabentoDbnDecoder.TradeRecordType,
            instrumentId, tsEvent);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(16, 8), price);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(24, 4), size);
        record[28] = (byte)'T'; record[29] = (byte)'B';
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(32, 8), tsRecv);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(44, 4), sequence);
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(48, 8), tsOut);
        return record;
    }

    private static byte[] Mapping(uint instrumentId, string input, string raw, bool tsOut)
    {
        var record = new byte[176 + (tsOut ? 8 : 0)];
        Header(record, 44, DatabentoDbnDecoder.SymbolMappingRecordType, instrumentId, 100);
        Encoding.ASCII.GetBytes(input).CopyTo(record, 16);
        Encoding.ASCII.GetBytes(raw).CopyTo(record, 87);
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(160, 8), 90);
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(168, 8), 1_000);
        if (tsOut) BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(176, 8), 110);
        return record;
    }

    private static byte[] SystemRecord(LiveGatewaySystemCode code, ulong tsEvent, ulong tsOut)
    {
        var record = new byte[328];
        Header(record, 80, DatabentoDbnDecoder.SystemRecordType, 0, tsEvent);
        record[319] = code switch
        {
            LiveGatewaySystemCode.Heartbeat => 0,
            LiveGatewaySystemCode.SubscriptionAcknowledged => 1,
            LiveGatewaySystemCode.SlowReaderWarning => 2,
            LiveGatewaySystemCode.ReplayCompleted => 3,
            LiveGatewaySystemCode.EndOfInterval => 4,
            _ => 255,
        };
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(320, 8), tsOut);
        return record;
    }

    private static byte[] ErrorRecord(byte code, ulong tsEvent, ulong tsOut)
    {
        var record = new byte[328];
        Header(record, 80, DatabentoDbnDecoder.ErrorRecordType, 0, tsEvent);
        record[318] = code; record[319] = 1;
        BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(320, 8), tsOut);
        return record;
    }

    private static LiveTradeEvent LiveTrade(string root, string contract, uint instrument,
        DateTimeOffset at, decimal price, decimal size, uint sequence) => new()
    {
        Provider = "Databento", RootSymbol = root, ContractSymbol = contract,
        InstrumentId = instrument, PublisherId = 1,
        TsEvent = UnixNanoseconds.FromDateTimeOffset(at),
        TsRecv = UnixNanoseconds.FromDateTimeOffset(at.AddTicks(1)),
        TsOut = UnixNanoseconds.FromDateTimeOffset(at.AddTicks(2)),
        LocalReceivedAt = at.AddTicks(3), Price = price, Size = size,
        Sequence = sequence, AggressorSide = LiveAggressorSide.Buy,
    };

    private static LiveBuiltBar[] HistoricalBars(IEnumerable<LiveTradeEvent> trades) =>
        trades.GroupBy(value => new { value.RootSymbol, value.ContractSymbol, value.InstrumentId,
                Open = new DateTimeOffset(value.TsEvent.ToDateTimeOffset().Year,
                    value.TsEvent.ToDateTimeOffset().Month, value.TsEvent.ToDateTimeOffset().Day,
                    value.TsEvent.ToDateTimeOffset().Hour, value.TsEvent.ToDateTimeOffset().Minute,
                    0, TimeSpan.Zero) })
            .Select(group =>
            {
                var ordered = group.OrderBy(value => value.TsEvent.Value).ThenBy(value => value.Sequence).ToArray();
                return new LiveBuiltBar(group.Key.RootSymbol, group.Key.ContractSymbol,
                    group.Key.InstrumentId, group.Key.Open, group.Key.Open.AddMinutes(1),
                    ordered[0].Price, ordered.Max(value => value.Price), ordered.Min(value => value.Price),
                    ordered[^1].Price, ordered.Sum(value => value.Size), ordered[0].TsEvent,
                    ordered[^1].TsEvent, ordered[^1].Sequence, ordered.Length, false);
            }).OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.RootSymbol).ToArray();

    private static LiveBuiltBar[] BuildLiveBars(IEnumerable<LiveTradeEvent> trades,
        DateTimeOffset watermark)
    {
        var builder = new LiveCandleBuilder(new()
        { AllowedLateTrade = TimeSpan.Zero, LateCorrectionWindow = TimeSpan.FromHours(2) });
        var output = new List<LiveBuiltBar>();
        foreach (var trade in trades.OrderBy(value => value.TsEvent.Value).ThenBy(value => value.InstrumentId))
            output.AddRange(builder.Process(trade).Finalized);
        output.AddRange(builder.AdvanceWatermark(UnixNanoseconds.FromDateTimeOffset(watermark)));
        return output.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.RootSymbol).ToArray();
    }

    private static IReadOnlyList<MarketBarValue> Aggregate(IReadOnlyList<LiveBuiltBar> source,
        string root, MarketTimeframe timeframe)
    {
        var bars = source.Where(value => value.RootSymbol == root).Select(value => new MarketBarValue(
            Guid.Empty, Guid.Empty, value.ContractSymbol, MarketTimeframe.OneMinute,
            value.OpenTimeUtc, value.CloseTimeUtc, value.Open, value.High, value.Low,
            value.Close, value.Volume)).ToArray();
        return timeframe == MarketTimeframe.OneMinute ? bars : new MarketBarAggregator().Aggregate(
            bars, timeframe, new(CandleAlignmentProfile.ProviderUtc));
    }

    private static string[] Canonical(IEnumerable<MarketBarValue> bars) => bars.Select(value =>
        $"{value.ContractSymbol}|{value.Timeframe}|{value.OpenTimeUtc:O}|{value.Open:0.#########}|{value.High:0.#########}|{value.Low:0.#########}|{value.Close:0.#########}|{value.Volume:0.#########}|{value.QualityStatus}").ToArray();

    private static void Header(Span<byte> record, byte words, byte type,
        uint instrumentId, ulong timestamp)
    {
        record[0] = words; record[1] = type;
        BinaryPrimitives.WriteUInt16LittleEndian(record[2..4], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(record[4..8], instrumentId);
        BinaryPrimitives.WriteUInt64LittleEndian(record[8..16], timestamp);
    }

    private static async Task<List<LiveGatewayEvent>> Read(IAsyncEnumerable<LiveGatewayEvent> source)
    { var values = new List<LiveGatewayEvent>(); await foreach (var value in source) values.Add(value); return values; }
    private static async Task WriteAsync(Stream stream, string value)
    { await stream.WriteAsync(Encoding.ASCII.GetBytes(value)); await stream.FlushAsync(); }
    private static async Task<string> ReadLineAsync(Stream stream)
    {
        var bytes = new List<byte>(); var buffer = new byte[1];
        while (await stream.ReadAsync(buffer) == 1 && buffer[0] != (byte)'\n') bytes.Add(buffer[0]);
        return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow { get; } = now; }

    private sealed class FragmentedReadStream(byte[] value, int fragmentSize) : MemoryStream(value)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, fragmentSize));
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, fragmentSize)]);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, fragmentSize)], cancellationToken);
    }
}

public sealed class DatabentoRawLiveSmokeTests(ITestOutputHelper output)
{
    [Fact]
    [Trait("Category", "LiveDatabentoRaw")]
    public async Task OptInRawGatewaySmokeTest()
    {
        var key = Environment.GetEnvironmentVariable("DATABENTO_API_KEY");
        var enabled = string.Equals(Environment.GetEnvironmentVariable("DATABENTO_LIVE_SMOKE_TEST"),
            "true", StringComparison.OrdinalIgnoreCase);
        if (!enabled || string.IsNullOrWhiteSpace(key))
        { output.WriteLine("Databento Raw smoke test was not requested; no provider call was made."); return; }
        var runtime = new LiveMarketDataRuntimeSettings { Enabled = true, TsOutEnabled = true };
        var provider = new DatabentoLiveSettings { ApiKey = key };
        var client = new DatabentoRawLiveClient(provider, runtime,
            new DatabentoRawAuthenticator(provider, runtime), new SystemClockAdapter());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var connection = await client.ConnectAsync(new(["NQ.FUT", "ES.FUT", "YM.FUT"]), timeout.Token);
        LiveGatewayEvent? first = null;
        await foreach (var value in connection.ReadAllAsync(timeout.Token)) { first = value; break; }
        first.Should().NotBeNull();
        output.WriteLine("Databento Raw session {0} returned {1}.", connection.Info.ProviderSessionId,
            first!.GetType().Name);
    }
    private sealed class SystemClockAdapter : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
}
