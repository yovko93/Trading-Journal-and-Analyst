using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Text;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Infrastructure.MarketData;

internal readonly record struct DbnRecordHeader(
    byte LengthWords,
    byte RecordType,
    ushort PublisherId,
    uint InstrumentId,
    ulong TimestampEventNanoseconds)
{
    public int ByteLength => checked(LengthWords * 4);
}

internal sealed record DbnMetadataHeader(byte Version, int Length, string Dataset);

internal static class DatabentoDbnDecoder
{
    internal const byte SupportedVersion = 3;
    internal const byte TradeRecordType = 0x00;
    internal const byte ErrorRecordType = 0x15;
    internal const byte SymbolMappingRecordType = 0x16;
    internal const byte SystemRecordType = 0x17;
    internal const long FixedPriceScale = 1_000_000_000L;
    internal const int RecordHeaderLength = 16;

    public static async Task<DbnMetadataHeader> ReadMetadataAsync(
        PipeReader reader, CancellationToken cancellationToken)
    {
        var prefix = await ReadExactlyAsync(reader, 8, cancellationToken);
        if (prefix[0] != (byte)'D' || prefix[1] != (byte)'B' || prefix[2] != (byte)'N')
            throw Protocol("The DBN metadata magic value is invalid.");
        var version = prefix[3];
        if (version != SupportedVersion)
            throw new LiveMarketDataException("LIVE_DBN_VERSION_UNSUPPORTED",
                $"DBN version {version} is unsupported; version {SupportedVersion} is required.", false);
        var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(prefix.AsSpan(4, 4)));
        if (length is < 100 or > 1_048_576)
            throw Protocol("The DBN metadata length is invalid.");
        var payload = await ReadExactlyAsync(reader, length, cancellationToken);
        var dataset = ReadCString(payload.AsSpan(0, 16));
        if (string.IsNullOrWhiteSpace(dataset)) throw Protocol("The DBN metadata dataset is missing.");
        return new(version, length, dataset);
    }

    public static async IAsyncEnumerable<LiveGatewayEvent> ReadRecordsAsync(
        PipeReader reader,
        bool tsOutEnabled,
        int maximumRecordBytes,
        IClock clock,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[] headerBytes;
            try { headerBytes = await ReadExactlyAsync(reader, RecordHeaderLength, cancellationToken); }
            catch (EndOfStreamException) { yield break; }
            var header = ParseHeader(headerBytes);
            var baseLength = header.ByteLength;
            if (baseLength < RecordHeaderLength || baseLength > maximumRecordBytes)
                throw Protocol("A DBN record length is outside the configured bounds.");
            var tailLength = baseLength - RecordHeaderLength + (tsOutEnabled ? sizeof(ulong) : 0);
            var tail = await ReadExactlyAsync(reader, tailLength, cancellationToken);
            var record = new byte[baseLength + (tsOutEnabled ? sizeof(ulong) : 0)];
            headerBytes.CopyTo(record, 0);
            tail.CopyTo(record, RecordHeaderLength);
            var localReceivedAt = clock.UtcNow;
            yield return DecodeRecord(record, header, tsOutEnabled, localReceivedAt);
        }
    }

    internal static DbnRecordHeader ParseHeader(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < RecordHeaderLength) throw Protocol("A DBN record header is truncated.");
        return new(bytes[0], bytes[1], BinaryPrimitives.ReadUInt16LittleEndian(bytes[2..4]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..8]),
            BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..16]));
    }

    internal static LiveGatewayEvent DecodeRecord(ReadOnlySpan<byte> record,
        DbnRecordHeader header, bool tsOutEnabled, DateTimeOffset localReceivedAt)
    {
        if (record.Length != header.ByteLength + (tsOutEnabled ? sizeof(ulong) : 0))
            throw Protocol("A DBN record is truncated.");
        var tsEvent = Timestamp(header.TimestampEventNanoseconds, "ts_event");
        UnixNanoseconds? tsOut = tsOutEnabled
            ? Timestamp(BinaryPrimitives.ReadUInt64LittleEndian(record[^8..]), "ts_out") : null;
        return header.RecordType switch
        {
            TradeRecordType => DecodeTrade(record, header, tsEvent, tsOut, localReceivedAt),
            SymbolMappingRecordType => DecodeMapping(record, header, tsEvent, localReceivedAt),
            SystemRecordType => DecodeSystem(record, tsEvent, tsOut, localReceivedAt),
            ErrorRecordType => DecodeError(record, tsEvent, tsOut, localReceivedAt),
            _ => throw new LiveMarketDataException("LIVE_DBN_RECORD_UNSUPPORTED",
                $"DBN record type 0x{header.RecordType:X2} is unsupported by the live adapter.", false),
        };
    }

    internal static decimal NormalizePrice(long encoded)
    {
        if (encoded == long.MaxValue)
            throw Protocol("A DBN trade contains an undefined price.");
        return encoded / (decimal)FixedPriceScale;
    }

    private static LiveGatewayTradeEvent DecodeTrade(ReadOnlySpan<byte> record,
        DbnRecordHeader header, UnixNanoseconds tsEvent, UnixNanoseconds? tsOut,
        DateTimeOffset localReceivedAt)
    {
        if (header.ByteLength != 48) throw Protocol("The DBN trade record length is invalid.");
        var action = (char)record[28];
        if (action != 'T') throw Protocol("The DBN trades schema contained a non-trade action.");
        return new(header.PublisherId, header.InstrumentId, tsEvent,
            Timestamp(BinaryPrimitives.ReadUInt64LittleEndian(record[32..40]), "ts_recv"),
            tsOut, localReceivedAt, NormalizePrice(BinaryPrimitives.ReadInt64LittleEndian(record[16..24])),
            BinaryPrimitives.ReadUInt32LittleEndian(record[24..28]),
            BinaryPrimitives.ReadUInt32LittleEndian(record[44..48]),
            record[29] switch { (byte)'B' => LiveAggressorSide.Buy,
                (byte)'A' => LiveAggressorSide.Sell, _ => LiveAggressorSide.None });
    }

    private static LiveGatewaySymbolMappingEvent DecodeMapping(ReadOnlySpan<byte> record,
        DbnRecordHeader header, UnixNanoseconds tsEvent, DateTimeOffset localReceivedAt)
    {
        if (header.ByteLength != 176) throw Protocol("The DBN symbol-mapping record length is invalid.");
        return new(header.InstrumentId, tsEvent, localReceivedAt,
            ReadCString(record[16..87]), ReadCString(record[87..158]),
            Timestamp(BinaryPrimitives.ReadUInt64LittleEndian(record[160..168]), "mapping_start"),
            Timestamp(BinaryPrimitives.ReadUInt64LittleEndian(record[168..176]), "mapping_end"));
    }

    private static LiveGatewaySystemEvent DecodeSystem(ReadOnlySpan<byte> record,
        UnixNanoseconds tsEvent, UnixNanoseconds? tsOut, DateTimeOffset localReceivedAt)
    {
        if (record[0] * 4 != 320) throw Protocol("The DBN system record length is invalid.");
        var code = record[319] switch
        {
            0 => LiveGatewaySystemCode.Heartbeat,
            1 => LiveGatewaySystemCode.SubscriptionAcknowledged,
            2 => LiveGatewaySystemCode.SlowReaderWarning,
            3 => LiveGatewaySystemCode.ReplayCompleted,
            4 => LiveGatewaySystemCode.EndOfInterval,
            _ => LiveGatewaySystemCode.Unknown,
        };
        return new(tsEvent, localReceivedAt, tsOut, code, code switch
        {
            LiveGatewaySystemCode.Heartbeat => "Heartbeat",
            LiveGatewaySystemCode.SubscriptionAcknowledged => "Subscription acknowledged",
            LiveGatewaySystemCode.SlowReaderWarning => "Slow reader warning",
            LiveGatewaySystemCode.ReplayCompleted => "Replay completed",
            LiveGatewaySystemCode.EndOfInterval => "End of interval",
            _ => "Informational system message",
        });
    }

    private static LiveGatewayErrorEvent DecodeError(ReadOnlySpan<byte> record,
        UnixNanoseconds tsEvent, UnixNanoseconds? tsOut, DateTimeOffset localReceivedAt)
    {
        if (record[0] * 4 != 320) throw Protocol("The DBN error record length is invalid.");
        var code = record[318] switch
        {
            1 => LiveGatewayErrorCode.AuthenticationFailed,
            2 => LiveGatewayErrorCode.ApiKeyDeactivated,
            3 => LiveGatewayErrorCode.ConnectionLimitExceeded,
            4 => LiveGatewayErrorCode.SymbolResolutionFailed,
            5 => LiveGatewayErrorCode.InvalidSubscription,
            6 => LiveGatewayErrorCode.InternalError,
            7 => LiveGatewayErrorCode.SkippedRecordsAfterSlowReading,
            8 => LiveGatewayErrorCode.ReplayDataAgedOut,
            _ => LiveGatewayErrorCode.Unknown,
        };
        var permanent = code is LiveGatewayErrorCode.AuthenticationFailed
            or LiveGatewayErrorCode.ApiKeyDeactivated
            or LiveGatewayErrorCode.InvalidSubscription
            or LiveGatewayErrorCode.SymbolResolutionFailed
            or LiveGatewayErrorCode.ReplayDataAgedOut
            or LiveGatewayErrorCode.Unknown;
        return new(tsEvent, localReceivedAt, tsOut, code, record[319] != 0,
            permanent, SafeError(code));
    }

    private static string SafeError(LiveGatewayErrorCode code) => code switch
    {
        LiveGatewayErrorCode.AuthenticationFailed => "Live authentication failed.",
        LiveGatewayErrorCode.ApiKeyDeactivated => "The configured live API key is inactive.",
        LiveGatewayErrorCode.ConnectionLimitExceeded => "The Databento live connection limit was reached.",
        LiveGatewayErrorCode.SymbolResolutionFailed => "A configured live parent symbol could not be resolved.",
        LiveGatewayErrorCode.InvalidSubscription => "Databento rejected the configured live subscription.",
        LiveGatewayErrorCode.InternalError => "The Databento live gateway reported an internal error.",
        LiveGatewayErrorCode.SkippedRecordsAfterSlowReading => "The live gateway skipped records after slow reading.",
        LiveGatewayErrorCode.ReplayDataAgedOut => "The requested intraday replay data has aged out.",
        _ => "The live gateway reported an unsupported error.",
    };

    private static UnixNanoseconds Timestamp(ulong value, string field)
    {
        if (value == ulong.MaxValue || value > long.MaxValue)
            throw Protocol($"The DBN {field} timestamp is undefined or out of range.");
        return new((long)value);
    }

    private static string ReadCString(ReadOnlySpan<byte> value)
    {
        var end = value.IndexOf((byte)0);
        if (end < 0) end = value.Length;
        return Encoding.UTF8.GetString(value[..end]);
    }

    private static async Task<byte[]> ReadExactlyAsync(
        PipeReader reader, int length, CancellationToken cancellationToken)
    {
        var output = new byte[length];
        var copied = 0;
        while (copied < length)
        {
            var result = await reader.ReadAsync(cancellationToken);
            var buffer = result.Buffer;
            var available = (int)Math.Min(buffer.Length, length - copied);
            if (available > 0)
            {
                buffer.Slice(0, available).CopyTo(output.AsSpan(copied, available));
                copied += available;
                var consumed = buffer.GetPosition(available);
                reader.AdvanceTo(consumed, consumed);
            }
            else
            {
                reader.AdvanceTo(buffer.Start, buffer.End);
            }
            if (result.IsCompleted && copied < length) throw new EndOfStreamException("The DBN stream ended mid-record.");
        }
        return output;
    }

    private static LiveMarketDataException Protocol(string message) =>
        new("LIVE_PROTOCOL_VIOLATION", message, false);
}
