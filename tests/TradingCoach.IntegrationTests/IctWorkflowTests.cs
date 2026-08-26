using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Contracts.Ict;
using TradingCoach.Contracts.MarketData;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class IctWorkflowTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset From = new(2026, 8, 20, 9, 55, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task IctMigrationCreatesTheAuditableBoundedContext()
    {
        await using var db = fixture.CreateDbContext();
        var migrations = await db.Database.GetAppliedMigrationsAsync();
        migrations.Should().Contain(value => value.EndsWith("AddDeterministicIctEngine", StringComparison.Ordinal));
        (await db.IctAnalysisRuns.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task SyntheticBatchAnalysisPersistsEvidenceSupportsQueriesAndIsIdempotent()
    {
        using var factory = fixture.CreateApiFactory(syntheticMarketDataEnabled: true);
        using var owner = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(owner,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await EnsureSyntheticMarketDataAsync(owner, factory);

        var first = await QueueAsync(owner);
        await ProcessIctAsync(factory, first.Id);
        var completed = await owner.GetFromJsonAsync<IctAnalysisRunResponse>(
            $"/api/ict/analyses/{first.Id:D}", JsonOptions);
        var features = await owner.GetFromJsonAsync<IctPagedResponse<IctFeatureResponse>>(
            $"/api/ict/analyses/{first.Id:D}/features?pageSize=200", JsonOptions);
        var swings = await owner.GetFromJsonAsync<IctPagedResponse<IctFeatureResponse>>(
            $"/api/ict/analyses/{first.Id:D}/features?featureType=SwingHigh&timeframe=OneMinute&pageSize=25",
            JsonOptions);
        var scenarios = await owner.GetFromJsonAsync<IctPagedResponse<IctScenarioResponse>>(
            $"/api/ict/analyses/{first.Id:D}/scenarios?pageSize=200", JsonOptions);
        var performance = await owner.GetFromJsonAsync<IctScenarioPerformanceResponse>(
            $"/api/ict/analyses/{first.Id:D}/performance", JsonOptions);

        completed!.Status.Should().BeOneOf(IctAnalysisRunStatus.Completed,
            IctAnalysisRunStatus.CompletedWithWarnings);
        completed.FeatureCount.Should().BeGreaterThan(0);
        completed.ProcessedBarCount.Should().Be(125);
        features!.TotalCount.Should().Be(completed.FeatureCount);
        swings!.Items.Should().NotBeEmpty().And.OnlyContain(value =>
            value.FeatureType == IctFeatureType.SwingHigh && value.Timeframe == MarketTimeframe.OneMinute);
        scenarios!.Items.Should().NotBeEmpty();
        scenarios.Items.SelectMany(value => value.Factors).Should().Contain(value =>
            value.Satisfied && value.EvidenceFeatureIds.Count > 0);
        performance!.ScenarioCount.Should().Be(scenarios!.TotalCount);
        var selectedScenario = scenarios.Items[0];
        var filteredScenarios = await owner.GetFromJsonAsync<IctPagedResponse<IctScenarioResponse>>(
            $"/api/ict/analyses/{first.Id:D}/scenarios?modelCode={selectedScenario.ModelCode}"
            + $"&direction={selectedScenario.Direction}&minimumScore={selectedScenario.Score}&pageSize=25", JsonOptions);
        filteredScenarios!.Items.Should().NotBeEmpty().And.OnlyContain(value =>
            value.ModelCode == selectedScenario.ModelCode && value.Direction == selectedScenario.Direction
            && value.Score >= selectedScenario.Score);

        var detail = await owner.GetFromJsonAsync<IctFeatureResponse>(
            $"/api/ict/features/{swings.Items[0].Id:D}", JsonOptions);
        detail!.EvidenceBars.Should().NotBeEmpty();
        detail.AlgorithmVersion.Should().NotBeNullOrWhiteSpace();

        var duplicate = await QueueAsync(owner);
        duplicate.Id.Should().Be(first.Id);
        var forced = await QueueAsync(owner, force: true);
        forced.Id.Should().NotBe(first.Id);
        forced.AnalysisInputHash.Should().Be(first.AnalysisInputHash);
        await ProcessIctAsync(factory, forced.Id);

        using var otherUser = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(otherUser,
            AuthenticationAndOwnershipTests.UniqueEmail());
        (await otherUser.GetAsync($"/api/ict/analyses/{first.Id:D}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otherUser.GetAsync($"/api/ict/features/{swings.Items[0].Id:D}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SourceRevisionMarksOverlappingCompletedAnalysisStale()
    {
        using var factory = fixture.CreateApiFactory(syntheticMarketDataEnabled: true);
        using var client = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await EnsureSyntheticMarketDataAsync(client, factory);
        var run = await QueueAsync(client);
        await ProcessIctAsync(factory, run.Id);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
            var product = await db.FindFuturesProductAsync("NQ", false, default);
            var bar = (await db.ListMarketBarsAsync(product!.Id, null,
                TradingCoach.Domain.Enums.MarketTimeframe.OneMinute, From, To, 1_000, default))[20];
            await scope.ServiceProvider.GetRequiredService<IIctAnalysisStalenessService>()
                .MarkOverlappingRunsStaleAsync(bar, To.AddMinutes(1), default);
        }

        var stale = await client.GetFromJsonAsync<IctAnalysisRunResponse>(
            $"/api/ict/analyses/{run.Id:D}", JsonOptions);
        stale!.IsStale.Should().BeTrue();
        stale.StaleReason.Should().Contain("Source market bar");
    }

    private static async Task EnsureSyntheticMarketDataAsync(HttpClient client,
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        await using (var checkScope = factory.Services.CreateAsyncScope())
        {
            var db = checkScope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
            var product = await db.FindFuturesProductAsync("NQ", false, default);
            if (product is not null && (await db.ListMarketBarsAsync(product.Id, null,
                    TradingCoach.Domain.Enums.MarketTimeframe.OneMinute, From, To, 1, default)).Count > 0)
                return;
        }
        var response = await client.PostAsync("/api/market-data/synthetic-fixture", null);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMarketDataJobProcessor>()
            .ProcessNextAsync("ict-fixture-loader", default);
    }

    private static async Task<IctAnalysisRunResponse> QueueAsync(HttpClient client, bool force = false)
    {
        var response = await client.PostAsJsonAsync("/api/ict/analyses", new RequestIctAnalysis
        {
            Symbol = "NQ", From = From, To = To, BaseTimeframe = MarketTimeframe.OneMinute,
            ConfigurationVersion = "ict-v1", ForceRecalculate = force,
        });
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Accepted, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<IctAnalysisRunResponse>(JsonOptions))!;
    }

    private static async Task ProcessIctAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid targetRunId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<IIctAnalysisJobProcessor>();
        var db = scope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            (await processor.ProcessNextAsync("integration-ict", default)).Should().BeTrue();
            var run = await db.FindIctAnalysisRunAsync(targetRunId, false, default);
            if (run?.Status is TradingCoach.Domain.Enums.IctAnalysisRunStatus.Completed
                or TradingCoach.Domain.Enums.IctAnalysisRunStatus.CompletedWithWarnings) return;
        }
        throw new InvalidOperationException($"ICT run {targetRunId:D} did not reach a completed state.");
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
