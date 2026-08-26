using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.MarketData;
using TradingCoach.Domain.Entities;
using DomainFuturesContractSelection = TradingCoach.Domain.Enums.FuturesContractSelection;
using DomainMarketDataProviderCapabilities = TradingCoach.Domain.Enums.MarketDataProviderCapabilities;
using DomainMarketDataIngestionType = TradingCoach.Domain.Enums.MarketDataIngestionType;
using DomainMarketDataQualityStatus = TradingCoach.Domain.Enums.MarketDataQualityStatus;
using DomainMarketDataGapStatus = TradingCoach.Domain.Enums.MarketDataGapStatus;
using DomainMarketTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class MarketDataWorkflowTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset FixtureFrom = new(2026, 8, 19, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FixtureTo = new(2026, 8, 20, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task MarketDataMigrationSeedsCanonicalProductsAndSpecifications()
    {
        await using var db = fixture.CreateDbContext();

        var products = await db.FuturesProducts.OrderBy(value => value.RootSymbol).ToArrayAsync();
        var applied = await db.Database.GetAppliedMigrationsAsync();

        applied.Should().Contain(value => value.EndsWith("AddMarketDataFoundation", StringComparison.Ordinal));
        products.Select(value => value.RootSymbol).Should().Equal("ES", "NQ", "YM");
        products.Single(value => value.RootSymbol == "NQ").Should().Match<FuturesProduct>(value =>
            value.TickSize == 0.25m && value.TickValue == 5m && value.PointValue == 20m);
        products.Single(value => value.RootSymbol == "ES").Should().Match<FuturesProduct>(value =>
            value.TickSize == 0.25m && value.TickValue == 12.50m && value.PointValue == 50m);
        products.Single(value => value.RootSymbol == "YM").Should().Match<FuturesProduct>(value =>
            value.TickSize == 1m && value.TickValue == 5m && value.PointValue == 5m);
    }

    [Fact]
    public async Task SyntheticFixtureIsIdempotentAndContinuousQueryMarksTheRoll()
    {
        using var factory = fixture.CreateApiFactory(syntheticMarketDataEnabled: true);
        using var client = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client,
            AuthenticationAndOwnershipTests.UniqueEmail());

        var firstJob = await QueueAndProcessSyntheticFixture(client, factory);
        var secondJob = await QueueAndProcessSyntheticFixture(client, factory);
        var ingestions = await client.GetFromJsonAsync<IReadOnlyList<MarketDataIngestionResponse>>(
            "/api/market-data/ingestions?limit=10", JsonOptions);
        var bars = await client.GetFromJsonAsync<IReadOnlyList<MarketBarResponse>>(
            BarsUrl("NQ", MarketTimeframe.OneMinute), JsonOptions);
        var fiveMinuteBars = await client.GetFromJsonAsync<IReadOnlyList<MarketBarResponse>>(
            BarsUrl("NQ", MarketTimeframe.FiveMinutes), JsonOptions);
        var gaps = await client.GetFromJsonAsync<IReadOnlyList<MarketDataGapResponse>>(
            "/api/market-data/gaps?status=Open&limit=10", JsonOptions);

        firstJob.Status.Should().Be(MarketDataJobStatus.Completed);
        secondJob.Status.Should().Be(MarketDataJobStatus.Completed);
        ingestions.Should().Contain(value => value.Type == MarketDataIngestionType.SyntheticFixture
            && value.InsertedCount > 0);
        ingestions.Should().Contain(value => value.Type == MarketDataIngestionType.SyntheticFixture
            && value.InsertedCount == 0 && value.DuplicateCount > 0);
        bars.Should().HaveCount(1_139);
        bars.Should().Contain(value => value.IsFirstBarAfterRoll
            && value.PreviousContractSymbol == "NQU6" && value.ContractSymbol == "NQZ6");
        bars.Should().NotContain(value => value.OpenTimeUtc == new DateTimeOffset(2026, 8, 20, 14, 1, 0, TimeSpan.Zero));
        fiveMinuteBars.Should().NotBeEmpty().And.OnlyContain(value => value.Timeframe == MarketTimeframe.FiveMinutes);
        gaps.Should().ContainSingle(value => value.RootSymbol == "NQ"
            && value.FromUtc == new DateTimeOffset(2026, 8, 20, 14, 1, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task CanonicalMarketDataIsSharedAcrossAuthenticatedUsers()
    {
        using var factory = fixture.CreateApiFactory();
        using var userA = factory.CreateClient();
        using var userB = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userA,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userB,
            AuthenticationAndOwnershipTests.UniqueEmail());

        var productsA = await userA.GetFromJsonAsync<IReadOnlyList<FuturesProductResponse>>(
            "/api/market-data/products", JsonOptions);
        var productsB = await userB.GetFromJsonAsync<IReadOnlyList<FuturesProductResponse>>(
            "/api/market-data/products", JsonOptions);

        productsA.Should().BeEquivalentTo(productsB);
        productsA.Should().HaveCount(3);
    }

    [Fact]
    public async Task DatabaseUniquenessMakesConcurrentBarWritesIdempotent()
    {
        var now = new DateTimeOffset(2026, 8, 18, 12, 0, 0, TimeSpan.Zero);
        Guid productId;
        Guid contractId;
        Guid ingestionId;
        await using (var setup = fixture.CreateDbContext())
        {
            productId = (await setup.FuturesProducts.SingleAsync(value => value.RootSymbol == "NQ")).Id;
            var contract = new FuturesContract(productId, $"NQF{Guid.NewGuid():N}"[..11], "IntegrationTest", "NQF99",
                "F", 2099, now.AddYears(-1), now.AddYears(1), now.AddYears(1), null,
                true, true, now.AddYears(-1), now);
            var ingestion = new MarketDataIngestionRun("IntegrationTest", DomainMarketDataIngestionType.HistoricalBackfill,
                "NQ", contract.Id, DomainMarketTimeframe.OneMinute, now, now.AddMinutes(1), null, now);
            setup.FuturesContracts.Add(contract);
            setup.MarketDataIngestionRuns.Add(ingestion);
            await setup.SaveChangesAsync();
            contractId = contract.Id;
            ingestionId = ingestion.Id;
        }

        await using var first = fixture.CreateDbContext();
        await using var second = fixture.CreateDbContext();
        var firstBar = CreateBar(productId, contractId, ingestionId, now);
        var secondBar = CreateBar(productId, contractId, ingestionId, now);

        var results = await Task.WhenAll(first.TryAddMarketBarAsync(firstBar, default),
            second.TryAddMarketBarAsync(secondBar, default));

        results.Should().ContainSingle(value => value);
        results.Should().ContainSingle(value => !value);
        await using var verification = fixture.CreateDbContext();
        (await verification.MarketBars.CountAsync(value => value.FuturesContractId == contractId
            && value.Timeframe == DomainMarketTimeframe.OneMinute && value.OpenTimeUtc == now)).Should().Be(1);
    }

    [Fact]
    public async Task HistoricalBackfillTracksDuplicatesRevisionsAndRepairsAGap()
    {
        var start = new DateTimeOffset(2026, 8, 21, 13, 30, 0, TimeSpan.Zero);
        var provider = new MutableHistoricalProvider();
        var symbol = $"NQH{Guid.NewGuid():N}"[..11];
        Guid contractId;
        await using (var setup = fixture.CreateDbContext())
        {
            var product = await setup.FuturesProducts.SingleAsync(value => value.RootSymbol == "NQ");
            var contract = new FuturesContract(product.Id, symbol, provider.ProviderName, symbol,
                "H", 2029, start.AddYears(-1), start.AddYears(3), start.AddYears(3), null,
                true, true, start.AddYears(-1), start);
            setup.FuturesContracts.Add(contract);
            await setup.SaveChangesAsync();
            contractId = contract.Id;
        }
        provider.Records = [Bar(symbol, start, 25_000m), Bar(symbol, start.AddMinutes(2), 25_002m)];
        using var factory = fixture.CreateApiFactory(marketDataEnabled: true, marketDataProvider: provider);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IMarketDataBackfillService>();
        var request = new MarketDataBackfillRequest("NQ", start, start.AddMinutes(3),
            DomainMarketTimeframe.OneMinute, DomainFuturesContractSelection.ExplicitContract,
            ExplicitContract: symbol);

        var first = await service.BackfillAsync(request, null, default);
        var identical = await service.BackfillAsync(request, null, default);
        provider.Records = [Bar(symbol, start, 25_001m), Bar(symbol, start.AddMinutes(2), 25_002m)];
        var changed = await service.BackfillAsync(request, null, default);

        await using var beforeRepair = fixture.CreateDbContext();
        var gap = await beforeRepair.MarketDataGaps.SingleAsync(value => value.FuturesContractId == contractId
            && value.FromUtc == start.AddMinutes(1));
        provider.Records =
        [
            Bar(symbol, start, 25_001m), Bar(symbol, start.AddMinutes(1), 25_001.50m),
            Bar(symbol, start.AddMinutes(2), 25_002m),
        ];
        var repaired = await service.RepairGapAsync(gap.Id, null, default);

        first.Inserted.Should().Be(2);
        first.Gaps.Should().Be(1);
        identical.Inserted.Should().Be(0);
        identical.Duplicates.Should().Be(2);
        changed.Updated.Should().Be(1);
        changed.Duplicates.Should().Be(1);
        repaired.Resolved.Should().BeTrue();
        repaired.Inserted.Should().Be(1);
        await using var verification = fixture.CreateDbContext();
        (await verification.MarketBarRevisions.CountAsync(value => value.MarketBar!.FuturesContractId == contractId))
            .Should().Be(1);
        (await verification.MarketDataGaps.SingleAsync(value => value.Id == gap.Id)).Status
            .Should().Be(DomainMarketDataGapStatus.Resolved);
    }

    private static async Task<MarketDataJobResponse> QueueAndProcessSyntheticFixture(
        HttpClient client, Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        var queuedResponse = await client.PostAsync("/api/market-data/synthetic-fixture", null);
        queuedResponse.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var queued = await queuedResponse.Content.ReadFromJsonAsync<MarketDataJobResponse>(JsonOptions);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<IMarketDataJobProcessor>();
            (await processor.ProcessNextAsync("integration-market-data", default)).Should().BeTrue();
        }
        return (await client.GetFromJsonAsync<MarketDataJobResponse>(
            $"/api/market-data/backfills/{queued!.Id:D}", JsonOptions))!;
    }

    private static string BarsUrl(string symbol, MarketTimeframe timeframe) =>
        $"/api/market-data/bars?symbol={symbol}&from={Uri.EscapeDataString(FixtureFrom.ToString("O"))}"
        + $"&to={Uri.EscapeDataString(FixtureTo.ToString("O"))}&timeframe={timeframe}&rollRule=Volume&limit=5000";

    private static MarketBar CreateBar(Guid productId, Guid contractId, Guid ingestionId, DateTimeOffset openTime) =>
        new(productId, contractId, DomainMarketTimeframe.OneMinute, openTime, openTime.AddMinutes(1),
            25_000m, 25_001m, 24_999m, 25_000.25m, 100m, "IntegrationTest", "TEST",
            null, DomainMarketDataQualityStatus.Valid, ingestionId, openTime.AddMinutes(1), openTime.AddMinutes(1));

    private static MarketBarRecord Bar(string symbol, DateTimeOffset openTime, decimal open) =>
        new(symbol, null, openTime, openTime.AddMinutes(1), open, open + 1m, open - 1m,
            open + 0.25m, 100m, openTime.AddMinutes(1), "integration-request");

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed class MutableHistoricalProvider : IHistoricalMarketDataProvider
    {
        public string ProviderName => "IntegrationProvider";
        public DomainMarketDataProviderCapabilities Capabilities => DomainMarketDataProviderCapabilities.HistoricalBars;
        public IReadOnlyList<MarketBarRecord> Records { get; set; } = [];
        public Task<IReadOnlyList<MarketInstrumentDefinition>> GetInstrumentDefinitionsAsync(
            InstrumentDefinitionQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MarketInstrumentDefinition>>([]);

        public async IAsyncEnumerable<MarketBarRecord> GetBarsAsync(HistoricalBarsRequest request,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var value in Records.Where(value => value.OpenTimeUtc >= request.From
                         && value.OpenTimeUtc < request.To).OrderBy(value => value.OpenTimeUtc))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return value;
                await Task.Yield();
            }
        }
    }
}
