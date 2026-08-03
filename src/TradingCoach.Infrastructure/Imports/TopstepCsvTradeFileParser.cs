using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CsvHelper;
using CsvHelper.Configuration;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Infrastructure.Importing;

public sealed partial class TopstepCsvTradeFileParser(IInstrumentNormalizer instrumentNormalizer)
    : IBrokerTradeFileParser
{
    private static readonly IReadOnlyDictionary<string, string[]> Aliases =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["tradeId"] = ["id", "tradeid"],
            ["contract"] = ["contractname", "contract", "symbol"],
            ["enteredAt"] = ["enteredat", "entrytime", "entrytimestamp"],
            ["exitedAt"] = ["exitedat", "exittime", "exittimestamp"],
            ["entryPrice"] = ["entryprice", "enteredprice"],
            ["exitPrice"] = ["exitprice", "exitedprice"],
            ["fees"] = ["fees", "fee"],
            ["pnl"] = ["pnl", "profitloss"],
            ["quantity"] = ["size", "quantity", "qty"],
            ["direction"] = ["type", "direction", "side"],
            ["commissions"] = ["commissions", "commission"],
        };
    private static readonly string[] RequiredSemanticFields =
    [
        "tradeId",
        "contract",
        "enteredAt",
        "exitedAt",
        "entryPrice",
        "exitPrice",
        "fees",
        "pnl",
        "quantity",
        "direction",
        "commissions",
    ];

    public ImportSource Source => ImportSource.TopstepCsv;

    public async Task<BrokerFileParseResult> ParseAsync(
        Stream stream,
        BrokerFileParseOptions options,
        CancellationToken cancellationToken)
    {
        var rows = new List<NormalizedBrokerExecutionRow>();
        var errors = new List<BrokerFileRowError>();
        var badRows = new HashSet<int>();
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            IgnoreBlankLines = true,
            TrimOptions = TrimOptions.Trim,
            BadDataFound = args => badRows.Add(args.Context.Parser?.Row ?? 0),
            MissingFieldFound = null,
            HeaderValidated = null,
            DetectDelimiter = true,
        };

        try
        {
            using var reader = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            using var csv = new CsvReader(reader, configuration);
            if (!await csv.ReadAsync().WaitAsync(cancellationToken))
            {
                return new([], [], [], 0, "The CSV file is empty.");
            }

            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? [];
            var mappingResult = ResolveHeaders(headers);
            if (mappingResult.Error is not null)
            {
                return new([], [], headers, 0, mappingResult.Error);
            }

            var totalRows = 0;
            while (await csv.ReadAsync().WaitAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                totalRows++;
                var sourceRowNumber = csv.Context.Parser!.Row;
                var rawData = BuildRawData(headers, csv);
                if (badRows.Contains(sourceRowNumber))
                {
                    errors.Add(new(
                        sourceRowNumber,
                        "MALFORMED_CSV_ROW",
                        "The CSV row contains malformed quoted or delimited data.",
                        rawData));
                    continue;
                }

                var parsed = ParseTrade(csv, mappingResult.Mapping!, sourceRowNumber, rawData, options);
                if (parsed.Rows is not null)
                {
                    rows.AddRange(parsed.Rows);
                }
                else
                {
                    errors.Add(parsed.Error!);
                }
            }

            return new(
                rows.OrderBy(row => row.ExecutedAt)
                    .ThenBy(row => row.SourceRowNumber)
                    .ThenBy(row => row.ExternalExecutionId, StringComparer.Ordinal)
                    .ToArray(),
                errors,
                headers,
                totalRows,
                null);
        }
        catch (DecoderFallbackException)
        {
            return new(rows, errors, [], rows.Count / 2 + errors.Count, "The CSV file is not valid UTF-8 text.");
        }
        catch (CsvHelperException exception)
        {
            return new(
                rows,
                errors,
                [],
                rows.Count / 2 + errors.Count,
                $"The CSV document could not be read: {exception.Message}");
        }
        catch (IOException exception)
        {
            return new(
                rows,
                errors,
                [],
                rows.Count / 2 + errors.Count,
                $"The uploaded file could not be read: {exception.Message}");
        }
    }

    private (IReadOnlyList<NormalizedBrokerExecutionRow>? Rows, BrokerFileRowError? Error) ParseTrade(
        CsvReader csv,
        IReadOnlyDictionary<string, int> mapping,
        int rowNumber,
        string rawData,
        BrokerFileParseOptions options)
    {
        var tradeId = NullIfWhiteSpace(Get(csv, mapping, "tradeId"));
        var contract = NullIfWhiteSpace(Get(csv, mapping, "contract"));
        if (tradeId is null)
        {
            return Error(rowNumber, "TRADE_ID_REQUIRED", "Topstep trade ID is required.", rawData);
        }

        if (contract is null)
        {
            return Error(rowNumber, "INSTRUMENT_REQUIRED", "Topstep contract name is required.", rawData);
        }

        if (!TryDirection(Get(csv, mapping, "direction"), out var direction))
        {
            return Error(rowNumber, "INVALID_DIRECTION", "Topstep trade type must be Long or Short.", rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "quantity"), out var quantity))
        {
            return Error(rowNumber, "INVALID_QUANTITY", "Size must be a positive decimal value.", rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "entryPrice"), out var entryPrice)
            || !TryPositiveDecimal(Get(csv, mapping, "exitPrice"), out var exitPrice))
        {
            return Error(
                rowNumber,
                "INVALID_PRICE",
                "Entry and exit prices must be positive decimal values.",
                rawData);
        }

        if (!TryNonNegativeDecimal(Get(csv, mapping, "fees"), out var fees))
        {
            return Error(rowNumber, "INVALID_FEES", "Fees must be a non-negative decimal value.", rawData);
        }

        if (!TryNonNegativeDecimal(Get(csv, mapping, "commissions"), out var commissions))
        {
            return Error(
                rowNumber,
                "INVALID_COMMISSION",
                "Commissions must be a non-negative decimal value.",
                rawData);
        }

        if (!decimal.TryParse(
                Get(csv, mapping, "pnl"),
                NumberStyles.Number | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out _))
        {
            return Error(rowNumber, "INVALID_PNL", "P&L must be a decimal value.", rawData);
        }

        var enteredAt = BrokerCsvTimestampParser.Parse(Get(csv, mapping, "enteredAt"), options.SourceTimeZoneId);
        if (enteredAt.Error is not null)
        {
            return Error(
                rowNumber,
                enteredAt.Error.Value.Code,
                $"Entry timestamp: {enteredAt.Error.Value.Message}",
                rawData);
        }

        var exitedAt = BrokerCsvTimestampParser.Parse(Get(csv, mapping, "exitedAt"), options.SourceTimeZoneId);
        if (exitedAt.Error is not null)
        {
            return Error(
                rowNumber,
                exitedAt.Error.Value.Code,
                $"Exit timestamp: {exitedAt.Error.Value.Message}",
                rawData);
        }

        if (exitedAt.Value < enteredAt.Value)
        {
            return Error(
                rowNumber,
                "INVALID_TRADE_CHRONOLOGY",
                "Exit timestamp cannot be before entry timestamp.",
                rawData);
        }

        var normalized = instrumentNormalizer.Normalize(contract);
        var entrySide = direction == TradeDirection.Long ? ExecutionSide.Buy : ExecutionSide.Sell;
        var exitSide = entrySide == ExecutionSide.Buy ? ExecutionSide.Sell : ExecutionSide.Buy;
        return (
            [
                new(
                    rowNumber,
                    normalized.Instrument,
                    normalized.ContractSymbol,
                    entrySide,
                    entryPrice,
                    quantity,
                    enteredAt.Value!.Value,
                    0m,
                    0m,
                    $"{tradeId}:entry",
                    tradeId,
                    rawData),
                new(
                    rowNumber,
                    normalized.Instrument,
                    normalized.ContractSymbol,
                    exitSide,
                    exitPrice,
                    quantity,
                    exitedAt.Value!.Value,
                    commissions,
                    fees,
                    $"{tradeId}:exit",
                    tradeId,
                    rawData),
            ],
            null);
    }

    private static (IReadOnlyDictionary<string, int>? Mapping, string? Error) ResolveHeaders(string[] headers)
    {
        var normalized = headers.Select(NormalizeHeader).ToArray();
        var mapping = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var semanticField in Aliases)
        {
            var matches = normalized
                .Select((header, index) => (header, index))
                .Where(item => semanticField.Value.Contains(item.header, StringComparer.Ordinal))
                .Select(item => item.index)
                .ToArray();
            if (matches.Length > 1)
            {
                return (null, $"Multiple columns match the Topstep '{semanticField.Key}' field.");
            }

            if (matches.Length == 1)
            {
                mapping[semanticField.Key] = matches[0];
            }
        }

        var missing = RequiredSemanticFields.Where(field => !mapping.ContainsKey(field)).ToArray();
        return missing.Length == 0
            ? (mapping, null)
            : (null, $"Missing required Topstep CSV column(s): {string.Join(", ", missing)}.");
    }

    private static string BuildRawData(string[] headers, CsvReader csv)
    {
        var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var index = 0; index < headers.Length; index++)
        {
            fields[headers[index]] = csv.TryGetField<string>(index, out var value) ? value : null;
        }

        return JsonSerializer.Serialize(fields);
    }

    private static string? Get(CsvReader csv, IReadOnlyDictionary<string, int> mapping, string field) =>
        mapping.TryGetValue(field, out var index) && csv.TryGetField<string>(index, out var value)
            ? value
            : null;

    private static bool TryDirection(string? value, out TradeDirection direction)
    {
        switch (NormalizeHeader(value ?? string.Empty))
        {
            case "long":
                direction = TradeDirection.Long;
                return true;
            case "short":
                direction = TradeDirection.Short;
                return true;
            default:
                direction = default;
                return false;
        }
    }

    private static bool TryPositiveDecimal(string? value, out decimal result) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result) && result > 0m;

    private static bool TryNonNegativeDecimal(string? value, out decimal result) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result) && result >= 0m;

    private static (
        IReadOnlyList<NormalizedBrokerExecutionRow>? Rows,
        BrokerFileRowError? Error) Error(
        int rowNumber,
        string code,
        string message,
        string rawData) => (null, new(rowNumber, code, message, rawData));

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeHeader(string header) =>
        HeaderPunctuation().Replace(header.Trim().ToLowerInvariant(), string.Empty);

    [GeneratedRegex("[^a-z0-9]")]
    private static partial Regex HeaderPunctuation();
}
