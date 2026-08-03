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
    private static readonly IReadOnlyDictionary<string, string[]> PerformanceAliases =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["instrument"] = ["instrument", "symbol", "product", "productcode", "root", "rootsymbol"],
            ["quantity"] = ["quantity", "qty", "size"],
            ["buyExecutionId"] = ["buyfillid"],
            ["sellExecutionId"] = ["sellfillid"],
            ["buyPrice"] = ["buyprice"],
            ["sellPrice"] = ["sellprice"],
            ["buyTimestamp"] = ["boughttimestamp"],
            ["sellTimestamp"] = ["soldtimestamp"],
        };
    private static readonly string[] PerformanceRequiredSemanticFields =
        [
            "instrument",
            "quantity",
            "buyExecutionId",
            "sellExecutionId",
            "buyPrice",
            "sellPrice",
            "buyTimestamp",
            "sellTimestamp",
        ];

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
            var performanceMappingResult = ResolvePerformanceHeaders(headers);
            if (performanceMappingResult.IsRecognized)
            {
                if (performanceMappingResult.Error is not null)
                {
                    return new([], [], headers, 0, performanceMappingResult.Error);
                }

                return await ParsePerformanceExportAsync(
                    csv,
                    headers,
                    performanceMappingResult.Mapping!,
                    badRows,
                    options,
                    cancellationToken);
            }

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

    private async Task<BrokerFileParseResult> ParsePerformanceExportAsync(
        CsvReader csv,
        string[] headers,
        IReadOnlyDictionary<string, int> mapping,
        HashSet<int> badRows,
        BrokerFileParseOptions options,
        CancellationToken cancellationToken)
    {
        var matches = new List<PerformanceMatch>();
        var errors = new List<BrokerFileRowError>();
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

            var parsed = ParsePerformanceMatch(csv, mapping, sourceRowNumber, rawData, options);
            if (parsed.Match is not null)
            {
                matches.Add(parsed.Match);
            }
            else
            {
                errors.Add(parsed.Error!);
            }
        }

        var fills = matches
            .SelectMany(match => new[]
            {
                new PerformanceFillAllocation(
                    match.SourceRowNumber,
                    match.Instrument,
                    match.ContractSymbol,
                    ExecutionSide.Buy,
                    match.BuyPrice,
                    match.Quantity,
                    match.BoughtAt,
                    match.BuyExecutionId,
                    match.RawDataJson),
                new PerformanceFillAllocation(
                    match.SourceRowNumber,
                    match.Instrument,
                    match.ContractSymbol,
                    ExecutionSide.Sell,
                    match.SellPrice,
                    match.Quantity,
                    match.SoldAt,
                    match.SellExecutionId,
                    match.RawDataJson),
            })
            .GroupBy(allocation => allocation.ExecutionId, StringComparer.Ordinal)
            .ToArray();
        var rows = new List<NormalizedBrokerExecutionRow>(fills.Length);
        foreach (var fill in fills)
        {
            var identities = fill
                .Select(item => new
                {
                    item.Instrument,
                    item.ContractSymbol,
                    item.Side,
                    item.Price,
                    item.ExecutedAt,
                })
                .Distinct()
                .ToArray();
            if (identities.Length != 1)
            {
                return new(
                    [],
                    errors,
                    headers,
                    totalRows,
                    $"Tradovate fill '{fill.Key}' has conflicting symbol, side, price, or timestamp values.");
            }

            var first = fill.OrderBy(item => item.SourceRowNumber).First();
            var sourceRows = fill
                .OrderBy(item => item.SourceRowNumber)
                .Select(item => new
                {
                    item.SourceRowNumber,
                    Values = JsonSerializer.Deserialize<Dictionary<string, string?>>(item.RawDataJson),
                })
                .ToArray();
            rows.Add(new(
                first.SourceRowNumber,
                first.Instrument,
                first.ContractSymbol,
                first.Side,
                first.Price,
                fill.Sum(item => item.Quantity),
                first.ExecutedAt,
                0m,
                0m,
                fill.Key,
                null,
                JsonSerializer.Serialize(new
                {
                    ExportFormat = "TradovatePerformance",
                    FillId = fill.Key,
                    Side = first.Side.ToString(),
                    ContributingRows = sourceRows,
                })));
        }

        return new(
            rows.OrderBy(row => row.ExecutedAt)
                .ThenBy(row => row.SourceRowNumber)
                .ThenBy(row => row.Side)
                .ThenBy(row => row.ExternalExecutionId, StringComparer.Ordinal)
                .ToArray(),
            errors,
            headers,
            totalRows,
            null);
    }

    private (PerformanceMatch? Match, BrokerFileRowError? Error) ParsePerformanceMatch(
        CsvReader csv,
        IReadOnlyDictionary<string, int> mapping,
        int rowNumber,
        string rawData,
        BrokerFileParseOptions options)
    {
        var instrumentValue = Get(csv, mapping, "instrument");
        if (string.IsNullOrWhiteSpace(instrumentValue))
        {
            return PerformanceError(rowNumber, "INSTRUMENT_REQUIRED", "Instrument or symbol is required.", rawData);
        }

        var buyExecutionId = NullIfWhiteSpace(Get(csv, mapping, "buyExecutionId"));
        var sellExecutionId = NullIfWhiteSpace(Get(csv, mapping, "sellExecutionId"));
        if (buyExecutionId is null || sellExecutionId is null)
        {
            return PerformanceError(
                rowNumber,
                "FILL_ID_REQUIRED",
                "Both buyFillId and sellFillId are required in a Tradovate performance export.",
                rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "quantity"), out var quantity))
        {
            return PerformanceError(rowNumber, "INVALID_QUANTITY", "Quantity must be a positive decimal value.", rawData);
        }

        if (!TryPositiveDecimal(Get(csv, mapping, "buyPrice"), out var buyPrice)
            || !TryPositiveDecimal(Get(csv, mapping, "sellPrice"), out var sellPrice))
        {
            return PerformanceError(
                rowNumber,
                "INVALID_PRICE",
                "Buy and sell prices must be positive decimal values.",
                rawData);
        }

        var buyTimestamp = BrokerCsvTimestampParser.Parse(Get(csv, mapping, "buyTimestamp"), options.SourceTimeZoneId);
        if (buyTimestamp.Error is not null)
        {
            return PerformanceError(
                rowNumber,
                buyTimestamp.Error.Value.Code,
                $"Buy timestamp: {buyTimestamp.Error.Value.Message}",
                rawData);
        }

        var sellTimestamp = BrokerCsvTimestampParser.Parse(Get(csv, mapping, "sellTimestamp"), options.SourceTimeZoneId);
        if (sellTimestamp.Error is not null)
        {
            return PerformanceError(
                rowNumber,
                sellTimestamp.Error.Value.Code,
                $"Sell timestamp: {sellTimestamp.Error.Value.Message}",
                rawData);
        }

        var normalized = instrumentNormalizer.Normalize(instrumentValue);
        return (
            new(
                rowNumber,
                normalized.Instrument,
                normalized.ContractSymbol,
                quantity,
                buyExecutionId,
                sellExecutionId,
                buyPrice,
                sellPrice,
                buyTimestamp.Value!.Value,
                sellTimestamp.Value!.Value,
                rawData),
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

    private static (
        bool IsRecognized,
        IReadOnlyDictionary<string, int>? Mapping,
        string? Error) ResolvePerformanceHeaders(string[] headers)
    {
        var normalized = headers.Select(NormalizeHeader).ToArray();
        var indicators = PerformanceAliases
            .Where(field => field.Key is not "instrument" and not "quantity")
            .SelectMany(field => field.Value)
            .ToHashSet(StringComparer.Ordinal);
        if (!normalized.Any(indicators.Contains))
        {
            return (false, null, null);
        }

        var mapping = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var semanticField in PerformanceAliases)
        {
            var matches = normalized
                .Select((header, index) => (header, index))
                .Where(item => semanticField.Value.Contains(item.header, StringComparer.Ordinal))
                .Select(item => item.index)
                .ToArray();
            if (matches.Length > 1)
            {
                return (
                    true,
                    null,
                    $"Multiple columns match the Tradovate performance '{semanticField.Key}' field.");
            }

            if (matches.Length == 1)
            {
                mapping[semanticField.Key] = matches[0];
            }
        }

        var missing = PerformanceRequiredSemanticFields
            .Where(field => !mapping.ContainsKey(field))
            .ToArray();
        return missing.Length > 0
            ? (
                true,
                null,
                $"Missing required Tradovate performance CSV column(s): {string.Join(", ", missing)}.")
            : (true, mapping, null);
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

        var timestampResult = BrokerCsvTimestampParser.Parse(Get(csv, mapping, "timestamp"), options.SourceTimeZoneId);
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

    private static (PerformanceMatch? Match, BrokerFileRowError? Error) PerformanceError(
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

    private sealed record PerformanceMatch(
        int SourceRowNumber,
        string Instrument,
        string? ContractSymbol,
        decimal Quantity,
        string BuyExecutionId,
        string SellExecutionId,
        decimal BuyPrice,
        decimal SellPrice,
        DateTimeOffset BoughtAt,
        DateTimeOffset SoldAt,
        string RawDataJson);

    private sealed record PerformanceFillAllocation(
        int SourceRowNumber,
        string Instrument,
        string? ContractSymbol,
        ExecutionSide Side,
        decimal Price,
        decimal Quantity,
        DateTimeOffset ExecutedAt,
        string ExecutionId,
        string RawDataJson);
}
