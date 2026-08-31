using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.MarketData;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Exceptions;
using TradingCoach.Infrastructure.Identity;
using DomainTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class LiveMarketDataWorkflowTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task MigrationCreatesLiveOperationalTablesAndMatchesModel()
    {
        await using var db = fixture.CreateDbContext();
        (await db.Database.GetAppliedMigrationsAsync()).Should()
            .Contain(value => value.EndsWith("AddLiveMarketDataPipeline", StringComparison.Ordinal));
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.LiveMarketDataCursors.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
        (await db.LiveMarketDataSessions.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
        (await db.LiveMarketDataLeases.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
        (await db.LiveMarketDataDiagnosticSnapshots.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task LeaseAllowsOneLeaderThenDeterministicExpiredFailover()
    {
        using var factory = fixture.CreateApiFactory();
        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<ILiveMarketDataStore>();
        var second = secondScope.ServiceProvider.GetRequiredService<ILiveMarketDataStore>();
        var lease = $"live-test-{Guid.NewGuid():N}";
        var now = new DateTimeOffset(2026, 8, 27, 12, 0, 0, TimeSpan.Zero);

        (await first.TryAcquireLeaseAsync(lease, "worker-a", now,
            TimeSpan.FromSeconds(30), default)).Should().BeTrue();
        (await second.TryAcquireLeaseAsync(lease, "worker-b", now.AddSeconds(5),
            TimeSpan.FromSeconds(30), default)).Should().BeFalse();
        (await second.TryAcquireLeaseAsync(lease, "worker-b", now.AddSeconds(31),
            TimeSpan.FromSeconds(30), default)).Should().BeTrue();
        (await first.RenewLeaseAsync(lease, "worker-a", now.AddSeconds(32),
            TimeSpan.FromSeconds(30), default)).Should().BeFalse();
        (await second.GetLeaseOwnerAsync(lease, now.AddSeconds(32), default)).Should().Be("worker-b");
        await second.ReleaseLeaseAsync(lease, "worker-b", default);
    }

    [Fact]
    public async Task CursorPersistsNanosecondOrdinalAndCannotMoveBackwards()
    {
        using var factory = fixture.CreateApiFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ILiveMarketDataStore>();
        var instrument = (uint)Random.Shared.Next(1_000_000, int.MaxValue);
        var now = DateTimeOffset.UtcNow;
        await store.UpsertCursorAsync("Databento", "GLBX.MDP3", "trades",
            new("NQ", instrument, new(1_772_000_000_123_456_789), 4, 99), now, default);

        var cursors = await store.ListCursorsAsync("Databento", "GLBX.MDP3", "trades", default);
        cursors.Should().ContainSingle(value => value.ProviderInstrumentId == instrument
            && value.LastTsEvent.Value == 1_772_000_000_123_456_789
            && value.RecordsSeenAtLastTsEvent == 4 && value.LastSequence == 99);
        var action = () => store.UpsertCursorAsync("Databento", "GLBX.MDP3", "trades",
            new("NQ", instrument, new(1_772_000_000_123_456_788), 1, 98), now, default);
        await action.Should().ThrowAsync<DomainValidationException>();
    }

    [Fact]
    public async Task LiveBarPersistenceIsIdempotentAndLateChangeCreatesRevision()
    {
        using var factory = fixture.CreateApiFactory();
        var now = new DateTimeOffset(2026, 8, 27, 13, 30, 0, TimeSpan.Zero);
        var rawSymbol = $"NQ{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        var instrument = (uint)Random.Shared.Next(1_000_000, int.MaxValue);
        Guid contractId;
        await using (var db = fixture.CreateDbContext())
        {
            var product = await db.FuturesProducts.SingleAsync(value => value.RootSymbol == "NQ");
            var contract = new FuturesContract(product.Id, rawSymbol, "Databento", rawSymbol,
                "Z", 2099, now.AddYears(-1), now.AddYears(1), now.AddYears(1), null,
                true, true, now.AddYears(-1), now);
            db.FuturesContracts.Add(contract); await db.SaveChangesAsync(); contractId = contract.Id;
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ILiveMarketDataStore>();
        var mapped = await store.ResolveInstrumentAsync("Databento", instrument, rawSymbol,
            "NQ.FUT", now, default);
        var run = await store.StartIngestionRunAsync("Databento", now, default);
        var first = Bar(rawSymbol, instrument, now, 25_000.25m, false);

        (await store.PersistBarAsync(run, "GLBX.MDP3", first, now, default)).Outcome
            .Should().Be(LiveBarPersistenceOutcome.Inserted);
        (await store.PersistBarAsync(run, "GLBX.MDP3", first, now.AddSeconds(1), default)).Outcome
            .Should().Be(LiveBarPersistenceOutcome.Duplicate);
        Guid analysisId;
        await using (var analysisDb = fixture.CreateDbContext())
        {
            var user = new ApplicationUser
            { UserName = $"live-{Guid.NewGuid():N}@example.test", Email = $"live-{Guid.NewGuid():N}@example.test" };
            var analysis = new IctAnalysisRun("NQ", contractId, now, now.AddMinutes(1),
                DomainTimeframe.OneMinute, "ict-v1", new string('A', 64), new string('B', 64),
                user.Id, 3, now);
            analysis.TryClaim("integration-test", now, TimeSpan.FromMinutes(1)).Should().BeTrue();
            analysis.Complete(0, 0, now);
            analysisDb.Users.Add(user); analysisDb.IctAnalysisRuns.Add(analysis);
            await analysisDb.SaveChangesAsync(); analysisId = analysis.Id;
        }
        (await store.PersistBarAsync(run, "GLBX.MDP3",
            Bar(rawSymbol, instrument, now, 25_000.50m, true), now.AddSeconds(2), default)).Outcome
            .Should().Be(LiveBarPersistenceOutcome.Revised);

        mapped.Should().NotBeNull().And.Match<LiveResolvedInstrument>(value =>
            value.FuturesContractId == contractId && value.RootSymbol == "NQ");
        await using var verification = fixture.CreateDbContext();
        (await verification.MarketBars.CountAsync(value => value.FuturesContractId == contractId)).Should().Be(1);
        (await verification.MarketBarRevisions.CountAsync(value =>
            value.MarketBar!.FuturesContractId == contractId)).Should().Be(1);
        (await verification.IctAnalysisRuns.SingleAsync(value => value.Id == analysisId))
            .IsStale.Should().BeTrue();
    }

    [Fact]
    public async Task LiveStatusEndpointIsAuthenticatedAndReportsDisabledWithoutCredentialLeak()
    {
        using var factory = fixture.CreateApiFactory(); using var client = factory.CreateClient();
        (await client.GetAsync("/api/market-data/live/status")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client,
            AuthenticationAndOwnershipTests.UniqueEmail());

        var response = await client.GetAsync("/api/market-data/live/status");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var status = await response.Content.ReadFromJsonAsync<LiveMarketDataStatusResponse>();
        status!.Enabled.Should().BeFalse(); status.ConnectionState.Should().Be("Disabled");
        body.ToUpperInvariant().Should().NotContain("APIKEY").And.NotContain("DATABENTO_API_KEY");
    }

    private static LiveBuiltBar Bar(string contract, uint instrument, DateTimeOffset open,
        decimal close, bool correction) => new("NQ", contract, instrument, open,
        open.AddMinutes(1), 25_000m, Math.Max(25_001m, close), 24_999m, close,
        10m, UnixNanoseconds.FromDateTimeOffset(open),
        UnixNanoseconds.FromDateTimeOffset(open.AddSeconds(30)), 2, 10, correction);
}
