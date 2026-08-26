using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.MarketData;
using Xunit.Abstractions;

namespace TradingCoach.Application.Tests;

public sealed class DatabentoHistoricalProviderTests
{
    [Fact]
    public async Task SendsOfficialEndpointDatasetBasicAuthAndJsonLineParameters()
    {
        HttpRequestMessage? captured = null; string? body = null;
        var provider = Provider(async (request, cancellationToken) =>
        {
            captured = request; body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonLine("{\"ts_event\":\"2026-08-20T13:30:00Z\",\"instrument_id\":42,\"open\":\"25000.25\",\"high\":\"25001.00\",\"low\":\"25000.00\",\"close\":\"25000.75\",\"volume\":10,\"symbol\":\"NQU6\"}");
        });
        var bars = await Read(provider.GetBarsAsync(new("NQU6", At(13, 30), At(13, 31),
            MarketTimeframe.OneMinute, "raw_symbol", "GLBX.MDP3", 10), CancellationToken.None));
        captured!.RequestUri!.AbsolutePath.Should().Be("/v0/timeseries.get_range");
        Encoding.UTF8.GetString(Convert.FromBase64String(captured.Headers.Authorization!.Parameter!)).Should().Be("db-test-key:");
        body.Should().Contain("dataset=GLBX.MDP3").And.Contain("schema=ohlcv-1m")
            .And.Contain("encoding=json").And.Contain("pretty_px=true").And.Contain("map_symbols=true");
        bars.Should().ContainSingle(); bars[0].ContractSymbol.Should().Be("NQU6"); bars[0].ProviderInstrumentId.Should().Be(42);
    }

    [Fact]
    public async Task ParentDefinitionRequestParsesOutrightFields()
    {
        string? body = null;
        var provider = Provider(async (request, cancellationToken) =>
        {
            body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonLine("{\"ts_recv\":\"2026-08-20T00:00:00Z\",\"instrument_id\":123,\"raw_symbol\":\"NQU6\",\"asset\":\"NQ\",\"instrument_class\":\"FUTURE\",\"expiration\":\"2026-09-18T13:30:00Z\",\"min_price_increment\":\"0.25\"}");
        });
        var values = await provider.GetInstrumentDefinitionsAsync(new(["NQ.FUT"], At(0, 0)), CancellationToken.None);
        body.Should().Contain("symbols=NQ.FUT").And.Contain("stype_in=parent").And.Contain("schema=definition");
        values.Single().Should().Match<MarketInstrumentDefinition>(value => value.RawSymbol == "NQU6"
            && value.ProviderInstrumentId == 123 && value.MinimumPriceIncrement == 0.25m);
    }

    [Fact]
    public async Task ContinuousSymbologyIsPassedWithoutInventingAdjustedPrices()
    {
        string? body = null;
        var provider = Provider(async (request, cancellationToken) => { body = await request.Content!.ReadAsStringAsync(cancellationToken); return JsonLine(BarJson); });
        _ = await Read(provider.GetBarsAsync(new("NQ.v.0", At(13, 30), At(13, 31), MarketTimeframe.OneMinute,
            "continuous", "GLBX.MDP3", 10), CancellationToken.None));
        body.Should().Contain("symbols=NQ.v.0").And.Contain("stype_in=continuous");
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task RetriesTransientResponsesThenSucceeds(HttpStatusCode status)
    {
        var calls = 0; var provider = Provider((_, _) => Task.FromResult(++calls == 1
            ? new HttpResponseMessage(status) { Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero) } }
            : JsonLine(BarJson)), retries: 2);
        (await Read(provider.GetBarsAsync(Request(), CancellationToken.None))).Should().ContainSingle(); calls.Should().Be(2);
    }

    [Fact]
    public async Task UnauthorizedIsPermanentAndNotRetried()
    {
        var calls = 0; var provider = Provider((_, _) => { calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)); });
        var action = async () => await Read(provider.GetBarsAsync(Request(), CancellationToken.None));
        var exception = (await action.Should().ThrowAsync<MarketDataException>()).Which;
        exception.ErrorCode.Should().Be("MARKET_DATA_PROVIDER_AUTH_FAILED"); exception.IsTransient.Should().BeFalse(); calls.Should().Be(1);
    }

    [Fact]
    public async Task MalformedRecordReturnsControlledFailure()
    {
        var provider = Provider((_, _) => Task.FromResult(JsonLine("{\"open\":1}")));
        var action = async () => await Read(provider.GetBarsAsync(Request(), CancellationToken.None));
        (await action.Should().ThrowAsync<MarketDataException>()).Which.ErrorCode.Should().Be("MARKET_DATA_PROVIDER_RECORD_INVALID");
    }

    [Fact]
    public async Task CallerCancellationIsPreserved()
    {
        var provider = Provider(async (_, token) => { await Task.Delay(Timeout.InfiniteTimeSpan, token); return JsonLine(BarJson); });
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        var action = async () => await Read(provider.GetBarsAsync(Request(), cancellation.Token));
        await action.Should().ThrowAsync<OperationCanceledException>();
    }

    private static DatabentoHistoricalMarketDataProvider Provider(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback, int retries = 1) =>
        new(new Factory(new HttpClient(new Handler(callback)) { BaseAddress = new Uri("https://hist.databento.com") }),
            new() { Enabled = true, ApiKey = "db-test-key", Dataset = "GLBX.MDP3",
                BaseUrl = new("https://hist.databento.com"), MaximumRetries = retries, RequestTimeout = TimeSpan.FromSeconds(2) });
    private static HistoricalBarsRequest Request() => new("NQU6", At(13, 30), At(13, 31),
        MarketTimeframe.OneMinute, "raw_symbol", "GLBX.MDP3", 10);
    private static DateTimeOffset At(int hour, int minute) => new(2026, 8, 20, hour, minute, 0, TimeSpan.Zero);
    private const string BarJson = "{\"ts_event\":\"2026-08-20T13:30:00Z\",\"instrument_id\":42,\"open\":\"25000.25\",\"high\":\"25001.00\",\"low\":\"25000.00\",\"close\":\"25000.75\",\"volume\":10,\"symbol\":\"NQU6\"}";
    private static HttpResponseMessage JsonLine(string value) => new(HttpStatusCode.OK)
    { Content = new StringContent(value + "\n", Encoding.UTF8, "application/json") };
    private static async Task<List<MarketBarRecord>> Read(IAsyncEnumerable<MarketBarRecord> values)
    { var result = new List<MarketBarRecord>(); await foreach (var value in values) result.Add(value); return result; }
    private sealed class Factory(HttpClient client) : IHttpClientFactory { public HttpClient CreateClient(string name) => client; }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => callback(request, cancellationToken); }
}

public sealed class DatabentoHistoricalLiveSmokeTests(ITestOutputHelper output)
{
    [Fact]
    [Trait("Category", "LiveDatabentoHistorical")]
    public async Task OptInHistoricalHttpSmokeTest()
    {
        var key = Environment.GetEnvironmentVariable("DATABENTO_API_KEY");
        var enabled = string.Equals(Environment.GetEnvironmentVariable("DATABENTO_HISTORICAL_SMOKE_TEST"),
            "true", StringComparison.OrdinalIgnoreCase);
        if (!enabled || string.IsNullOrWhiteSpace(key))
        { output.WriteLine("Databento historical smoke test was not requested; no provider call was made."); return; }
        using var client = new HttpClient { BaseAddress = new Uri("https://hist.databento.com") };
        var provider = new DatabentoHistoricalMarketDataProvider(new SingleClientFactory(client), new()
        { Enabled = true, ApiKey = key, Dataset = "GLBX.MDP3", BaseUrl = client.BaseAddress,
            MaximumRetries = 2, RequestTimeout = TimeSpan.FromSeconds(30) });
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(-1);
        var start = new DateTimeOffset(date, new TimeOnly(14, 30), TimeSpan.Zero);
        var end = start.AddMinutes(5);
        var values = new List<MarketBarRecord>();
        await foreach (var value in provider.GetBarsAsync(new("NQ.c.0", start, end,
                           MarketTimeframe.OneMinute, "continuous", "GLBX.MDP3", 5), CancellationToken.None))
            values.Add(value);
        values.Should().NotBeEmpty().And.OnlyContain(value => value.OpenTimeUtc >= start && value.OpenTimeUtc < end);
        output.WriteLine("Databento historical smoke parsed {0} records.", values.Count);
    }
    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory { public HttpClient CreateClient(string name) => client; }
}
