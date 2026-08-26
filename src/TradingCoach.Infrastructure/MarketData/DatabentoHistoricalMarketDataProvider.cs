using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Infrastructure.MarketData;

public sealed class DatabentoHistoricalMarketDataProvider(
    IHttpClientFactory clients, DatabentoMarketDataSettings settings) : IHistoricalMarketDataProvider
{
    public string ProviderName => "Databento";
    public MarketDataProviderCapabilities Capabilities =>
        MarketDataProviderCapabilities.HistoricalDefinitions
        | MarketDataProviderCapabilities.HistoricalBars
        | MarketDataProviderCapabilities.ParentSymbology
        | MarketDataProviderCapabilities.ContinuousSymbology;

    public async Task<IReadOnlyList<MarketInstrumentDefinition>> GetInstrumentDefinitionsAsync(
        InstrumentDefinitionQuery query, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var values = new List<MarketInstrumentDefinition>();
        foreach (var parent in query.ParentSymbols.OrderBy(value => value, StringComparer.Ordinal))
        {
            var payload = Parameters(query.Dataset, parent, "definition", query.AsOf.Date,
                query.AsOf.Date.AddDays(1), "parent", 100_000);
            using var response = await SendAsync(payload, cancellationToken);
            await foreach (var line in ReadLines(response, cancellationToken))
            {
                try { values.Add(DatabentoResponseParser.ParseDefinition(line, parent)); }
                catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException)
                {
                    throw new MarketDataException("MARKET_DATA_PROVIDER_RECORD_INVALID",
                        "Databento returned a malformed instrument definition.", MarketDataErrorKind.PermanentProvider, null, exception);
                }
            }
        }
        return values;
    }

    public async IAsyncEnumerable<MarketBarRecord> GetBarsAsync(HistoricalBarsRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var schema = request.Timeframe switch
        {
            MarketTimeframe.OneSecond => "ohlcv-1s",
            MarketTimeframe.OneMinute => "ohlcv-1m",
            MarketTimeframe.OneDay => "ohlcv-1d",
            _ => throw new MarketDataException("MARKET_DATA_INVALID_TIMEFRAME",
                "Databento Historical supports direct 1-second, 1-minute, and 1-day bars in this adapter.", MarketDataErrorKind.Validation),
        };
        var payload = Parameters(request.Dataset, request.Symbol, schema, request.From,
            request.To, request.InputSymbology, request.Limit);
        using var response = await SendAsync(payload, cancellationToken);
        var requestId = Header(response, "X-Request-Id") ?? Header(response, "Request-Id");
        await foreach (var line in ReadLines(response, cancellationToken))
        {
            MarketBarRecord record;
            try { record = DatabentoResponseParser.ParseBar(line, request.Timeframe, request.Symbol, requestId); }
            catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException)
            {
                throw new MarketDataException("MARKET_DATA_PROVIDER_RECORD_INVALID",
                    "Databento returned a malformed OHLCV record.", MarketDataErrorKind.PermanentProvider, null, exception);
            }
            yield return record;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        IReadOnlyDictionary<string, string> payload, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/v0/timeseries.get_range")
            { Content = new FormUrlEncodedContent(payload) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.ApiKey}:")));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(settings.RequestTimeout);
            try
            {
                var response = await clients.CreateClient("DatabentoHistorical").SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (response.IsSuccessStatusCode) return response;
                var failure = MapFailure(response);
                if (!failure.IsTransient || attempt >= settings.MaximumRetries) { response.Dispose(); throw failure; }
                var delay = failure.RetryAfter ?? TimeSpan.FromMilliseconds(Math.Min(8_000, Math.Pow(2, attempt) * 250 + attempt * 137));
                response.Dispose(); await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt >= settings.MaximumRetries) throw new MarketDataException("MARKET_DATA_PROVIDER_TIMEOUT",
                    "The Databento request timed out.", MarketDataErrorKind.TransientProvider);
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 250 + attempt * 137), cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                if (attempt >= settings.MaximumRetries) throw new MarketDataException("MARKET_DATA_PROVIDER_UNAVAILABLE",
                    "The Databento Historical service is temporarily unavailable.", MarketDataErrorKind.TransientProvider, null, exception);
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 250 + attempt * 137), cancellationToken);
            }
        }
    }

    private void EnsureConfigured()
    {
        if (!settings.Enabled) throw new MarketDataException("MARKET_DATA_PROVIDER_DISABLED",
            "The Databento Historical provider is disabled.", MarketDataErrorKind.ServiceUnavailable);
        if (string.IsNullOrWhiteSpace(settings.ApiKey)) throw new MarketDataException("MARKET_DATA_PROVIDER_AUTH_FAILED",
            "The Databento Historical API key is not configured.", MarketDataErrorKind.Authentication);
    }

    private static Dictionary<string, string> Parameters(string dataset, string symbols, string schema,
        DateTimeOffset start, DateTimeOffset end, string stype, int limit) => new(StringComparer.Ordinal)
    {
        ["dataset"] = dataset, ["symbols"] = symbols, ["schema"] = schema,
        ["start"] = start.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        ["end"] = end.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        ["stype_in"] = stype, ["stype_out"] = "instrument_id", ["encoding"] = "json",
        ["pretty_px"] = "true", ["pretty_ts"] = "true", ["map_symbols"] = "true",
        ["limit"] = limit.ToString(CultureInfo.InvariantCulture),
    };

    private static MarketDataException MapFailure(HttpResponseMessage response)
    {
        var retry = response.Headers.RetryAfter?.Delta;
        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new("MARKET_DATA_PROVIDER_AUTH_FAILED",
                "Databento rejected the configured credentials or entitlement.", MarketDataErrorKind.Authentication),
            HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => new("MARKET_DATA_PROVIDER_RATE_LIMITED",
                "Databento temporarily limited the historical request.", MarketDataErrorKind.TransientProvider, retry),
            >= HttpStatusCode.InternalServerError => new("MARKET_DATA_PROVIDER_UNAVAILABLE",
                "Databento Historical is temporarily unavailable.", MarketDataErrorKind.TransientProvider, retry),
            _ => new("MARKET_DATA_PROVIDER_REQUEST_INVALID",
                "Databento rejected the historical request.", MarketDataErrorKind.PermanentProvider),
        };
    }

    private static async IAsyncEnumerable<string> ReadLines(HttpResponseMessage response,
        [EnumeratorCancellation] CancellationToken token)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(token) is { } line)
            if (!string.IsNullOrWhiteSpace(line)) yield return line;
    }
    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
}

internal static class DatabentoResponseParser
{
    public static MarketInstrumentDefinition ParseDefinition(string json, string parent)
    {
        using var document = JsonDocument.Parse(json); var root = document.RootElement;
        var raw = Text(root, "raw_symbol") ?? Text(root, "symbol") ?? throw new FormatException("raw_symbol missing");
        var asset = Text(root, "asset") ?? new string(raw.TakeWhile(char.IsLetter).ToArray());
        var instrumentClass = Text(root, "instrument_class") ?? throw new FormatException("instrument_class missing");
        var expiration = Timestamp(root, "expiration");
        var effective = OptionalTimestamp(root, "ts_recv") ?? OptionalTimestamp(root, "ts_event") ?? expiration.AddYears(-1);
        return new(asset.ToUpperInvariant(), raw.ToUpperInvariant(), raw.ToUpperInvariant(), InstrumentId(root),
            instrumentClass, expiration, OptionalTimestamp(root, "activation"), OptionalTimestamp(root, "last_trade"),
            OptionalDecimal(root, "min_price_increment"), effective);
    }

    public static MarketBarRecord ParseBar(string json, MarketTimeframe timeframe, string requestedSymbol, string? requestId)
    {
        using var document = JsonDocument.Parse(json); var root = document.RootElement;
        var openTime = OptionalTimestamp(root, "ts_event")
            ?? (root.TryGetProperty("hd", out var header) ? OptionalTimestamp(header, "ts_event") : null)
            ?? throw new FormatException("ts_event missing");
        var symbol = Text(root, "symbol") ?? requestedSymbol;
        return new(symbol.ToUpperInvariant(), InstrumentId(root), openTime,
            openTime.AddSeconds((int)timeframe), Decimal(root, "open"), Decimal(root, "high"),
            Decimal(root, "low"), Decimal(root, "close"), Decimal(root, "volume"), openTime, requestId);
    }

    private static long? InstrumentId(JsonElement root)
    {
        if (root.TryGetProperty("instrument_id", out var value)) return Long(value);
        return root.TryGetProperty("hd", out var header) && header.TryGetProperty("instrument_id", out value) ? Long(value) : null;
    }
    private static long? Long(JsonElement value) => value.ValueKind switch
    { JsonValueKind.Number => value.GetInt64(), JsonValueKind.String => long.Parse(value.GetString()!, CultureInfo.InvariantCulture), _ => null };
    private static string? Text(JsonElement root, string name) => root.TryGetProperty(name, out var value)
        && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;
    private static decimal Decimal(JsonElement root, string name) => root.TryGetProperty(name, out var value)
        ? value.ValueKind == JsonValueKind.Number ? value.GetDecimal()
            : decimal.Parse(value.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture)
        : throw new FormatException($"{name} missing");
    private static decimal? OptionalDecimal(JsonElement root, string name) => root.TryGetProperty(name, out var value)
        && value.ValueKind != JsonValueKind.Null ? Decimal(root, name) : null;
    private static DateTimeOffset Timestamp(JsonElement root, string name) => OptionalTimestamp(root, name)
        ?? throw new FormatException($"{name} missing");
    private static DateTimeOffset? OptionalTimestamp(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.Number)
        {
            var nanos = value.GetInt64(); return DateTimeOffset.FromUnixTimeMilliseconds(nanos / 1_000_000);
        }
        var text = value.GetString()!;
        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            return parsed.ToUniversalTime();
        throw new FormatException($"{name} invalid");
    }
}
