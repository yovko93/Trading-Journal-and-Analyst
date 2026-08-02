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

public sealed partial class TradovateCsvTradeFileParser(IInstrumentNormalizer instrumentNormalizer)
    : IBrokerTradeFileParser
{
    private static readonly IReadOnlyDictionary<string, string[]> Aliases =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["instrument"] = ["instrument", "symbol", "product", "productcode", "root", "rootsymbol"],
            ["contract"] = ["contract", "contractsymbol", "contractname", "fullsymbol"],
            ["side"] = ["side", "buysell", "action", "direction"],
            ["quantity"] = ["quantity", "qty", "filledqty", "fillquantity", "size"],
            ["price"] = ["price", "fillprice", "executionprice", "avgprice"],
            ["timestamp"] = ["timestamp", "executedat", "executiontime", "filltime", "time", "dateandtime"],
            ["executionId"] = ["executionid", "execid", "fillexecutionid", "fillid"],
            ["orderId"] = ["orderid", "externalorderid", "ordernumber"],
            ["commission"] = ["commission", "commissions", "brokercommission"],
            ["fees"] = ["fees", "fee", "exchangefees", "clearingfees"],
            ["account"] = ["account", "accountid", "accountname"],
        };
    private static readonly string[] RequiredSemanticFields =
        ["instrument", "side", "quantity", "price", "timestamp"];

    public ImportSource Source => ImportSource.TradovateCsv;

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

                var parsed = ParseRow(csv, mappingResult.Mapping!, sourceRowNumber, rawData, options);
                if (parsed.Row is not null)
                {
                    rows.Add(parsed.Row);
                }
                else
                {
                    errors.Add(parsed.Error!);
                }
            }

            return new(rows, errors, headers, totalRows, null);
        }
        catch (DecoderFallbackException)
        {
            return new(rows, errors, [], rows.Count + errors.Count, "The CSV file is not valid UTF-8 text.");
        }
        catch (CsvHelperException exception)
        {
            return new(rows, errors, [], rows.Count + errors.Count, $"The CSV document could not be read: {exception.Message}");
        }
        catch (IOException exception)
        {
            return new(rows, errors, [], rows.Count + errors.Count, $"The uploaded file could not be read: {exception.Message}");
        }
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
                return (null, $"Multiple columns match the '{semanticField.Key}' field. Remove the conflicting columns.");
            }

            if (matches.Length == 1)
            {
                mapping[semanticField.Key] = matches[0];
            }
        }

        var missing = RequiredSemanticFields
            .Where(field => !mapping.ContainsKey(field))
            .ToArray();
        return missing.Length > 0
            ? (null, $"Missing required CSV column(s): {string.Join(", ", missing)}.")
            : (mapping, null);
    }

    private (NormalizedBrokerExecutionRow? Row, BrokerFileRowError? Error) ParseRow(
        CsvReader csv,
        IReadOnlyDictionary<string, int> mapping,
        int rowNumber,
        string rawData,
        BrokerFileParseOptions options)
    {
        var instrumentValue = Get(csv, mapping, "instrument");
        var contractValue = Get(csv, mapping, "contract");
        if (string.IsNullOrWhiteSpace(instrumentValue))
        {
            return Error(rowNumber, "INSTRUMENT_REQUIRED", "Instrument or symbol is required.", rawData);
        }

        if (!TrySide(Get(csv, mapping, "side"), out var side))
        {
            return Error(rowNumber, "INVALID_SIDE", "Side must be Buy, Sell, B, S, Long, or Short.", rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "quantity"), out var quantity))
        {
            return Error(rowNumber, "INVALID_QUANTITY", "Quantity must be a positive decimal value.", rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "price"), out var price))
        {
            return Error(rowNumber, "INVALID_PRICE", "Price must be a positive decimal value.", rawData);
        }

        if (!TryNonNegativeOptionalDecimal(Get(csv, mapping, "commission"), out var commission))
        {
            return Error(rowNumber, "INVALID_COMMISSION", "Commission cannot be negative and must be a decimal value.", rawData);
        }

        if (!TryNonNegativeOptionalDecimal(Get(csv, mapping, "fees"), out var fees))
        {
            return Error(rowNumber, "INVALID_FEES", "Fees cannot be negative and must be a decimal value.", rawData);
        }

        var timestampResult = ParseTimestamp(Get(csv, mapping, "timestamp"), options.SourceTimeZoneId);
        if (timestampResult.Error is not null)
        {
            return Error(rowNumber, timestampResult.Error.Value.Code, timestampResult.Error.Value.Message, rawData);
        }

        var normalized = instrumentNormalizer.Normalize(instrumentValue, contractValue);
        return (
            new(
                rowNumber,
                normalized.Instrument,
                normalized.ContractSymbol,
                side,
                price,
                quantity,
                timestampResult.Value!.Value,
                commission,
                fees,
                NullIfWhiteSpace(Get(csv, mapping, "executionId")),
                NullIfWhiteSpace(Get(csv, mapping, "orderId")),
                rawData),
            null);
    }

    private static (DateTimeOffset? Value, (string Code, string Message)? Error) ParseTimestamp(
        string? value,
        string? sourceTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, ("TIMESTAMP_REQUIRED", "Execution timestamp is required."));
        }

        var trimmed = value.Trim();
        if (ExplicitOffset().IsMatch(trimmed))
        {
            return DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind,
                out var offsetTimestamp)
                ? (offsetTimestamp.ToUniversalTime(), null)
                : (null, ("INVALID_TIMESTAMP", "Execution timestamp is invalid."));
        }

        if (!DateTime.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var naiveTimestamp))
        {
            return (null, ("INVALID_TIMESTAMP", "Execution timestamp is invalid."));
        }

        if (string.IsNullOrWhiteSpace(sourceTimeZoneId))
        {
            return (null, ("SOURCE_TIME_ZONE_REQUIRED",
                "A source time zone is required when a timestamp has no UTC offset."));
        }

        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(sourceTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return (null, ("INVALID_SOURCE_TIME_ZONE", $"The source time zone '{sourceTimeZoneId}' is invalid."));
        }
        catch (InvalidTimeZoneException)
        {
            return (null, ("INVALID_SOURCE_TIME_ZONE", $"The source time zone '{sourceTimeZoneId}' is invalid."));
        }

        naiveTimestamp = DateTime.SpecifyKind(naiveTimestamp, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(naiveTimestamp))
        {
            return (null, ("INVALID_DST_TIMESTAMP", "The timestamp falls in a daylight-saving time gap."));
        }

        if (zone.IsAmbiguousTime(naiveTimestamp))
        {
            return (null, ("AMBIGUOUS_DST_TIMESTAMP",
                "The timestamp is ambiguous during a daylight-saving time transition; include an explicit offset."));
        }

        return (new DateTimeOffset(naiveTimestamp, zone.GetUtcOffset(naiveTimestamp)).ToUniversalTime(), null);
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

    private static bool TrySide(string? value, out ExecutionSide side)
    {
        switch (NormalizeHeader(value ?? string.Empty))
        {
            case "buy":
            case "b":
            case "long":
                side = ExecutionSide.Buy;
                return true;
            case "sell":
            case "s":
            case "short":
                side = ExecutionSide.Sell;
                return true;
            default:
                side = default;
                return false;
        }
    }

    private static bool TryPositiveDecimal(string? value, out decimal result) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result) && result > 0;

    private static bool TryNonNegativeOptionalDecimal(string? value, out decimal result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = 0m;
            return true;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result)
            && result >= 0;
    }

    private static (NormalizedBrokerExecutionRow? Row, BrokerFileRowError? Error) Error(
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

    [GeneratedRegex("(?:Z|[+-]\\d{2}:?\\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitOffset();
}
