using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Ict;
using TradingCoach.Contracts.MarketAnalysis;
using TradingCoach.Contracts.MarketData;
using ContractAiStatus = TradingCoach.Contracts.Enums.IctMarketAiAnalysisStatus;
using ContractLanguage = TradingCoach.Contracts.Enums.WeeklyReviewAiOutputLanguage;
using DomainTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class IctMarketAiWorkflowTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset From = new(2026, 8, 20, 9, 55, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AsOf = new(2026, 8, 20, 11, 59, 0, TimeSpan.Zero);

    [Fact]
    public async Task MigrationCreatesMarketAnalysisAndNormalizedSourceTables()
    {
        await using var db = fixture.CreateDbContext();
        (await db.Database.GetAppliedMigrationsAsync()).Should()
            .Contain(value => value.EndsWith("AddIctAiMarketAnalyst", StringComparison.Ordinal));
        (await db.IctMarketAiAnalyses.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
        (await db.IctMarketAiAnalysisIctRuns.CountAsync()).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task LicensingGuardBlocksQueueButDoesNotCallProvider()
    {
        var provider = new DeterministicMarketAiProvider();
        using var disabledFactory = fixture.CreateApiFactory(marketAiProvider: provider);
        using var disabled = disabledFactory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(disabled,
            AuthenticationAndOwnershipTests.UniqueEmail());
        var request = new IctMarketAiRequest { AsOfUtc = AsOf };
        var disabledResponse = await disabled.PostAsJsonAsync("/api/market-analysis/ai-analyses", request);

        using var unapprovedFactory = fixture.CreateApiFactory(marketAiEnabled: true,
            marketAiProvider: provider);
        using var unapproved = unapprovedFactory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(unapproved,
            AuthenticationAndOwnershipTests.UniqueEmail());
        var unapprovedResponse = await unapproved.PostAsJsonAsync(
            "/api/market-analysis/ai-analyses", request);

        disabledResponse.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await disabledResponse.Content.ReadAsStringAsync()).Should().Contain("MARKET_ANALYSIS_AI_DISABLED");
        unapprovedResponse.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await unapprovedResponse.Content.ReadAsStringAsync()).Should().Contain("MARKET_DATA_AI_USE_NOT_APPROVED");
        provider.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExactPreviewFakeProviderPersistenceIdempotencyOwnershipAndStalenessWork()
    {
        var provider = new DeterministicMarketAiProvider();
        using var factory = fixture.CreateApiFactory(marketAiEnabled: true,
            marketDataAiUseApproved: true, marketAiProvider: provider,
            syntheticMarketDataEnabled: true);
        using var owner = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(owner,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await EnsureSyntheticMarketDataAsync(owner, factory);
        foreach (var symbol in new[] { "NQ", "ES", "YM" })
        {
            var run = await QueueIctAsync(owner, symbol);
            await ProcessIctAsync(factory, run.Id);
        }

        var request = new IctMarketAiRequest { AsOfUtc = AsOf,
            OutputLanguage = ContractLanguage.Bulgarian };
        var previewResponse = await owner.PostAsJsonAsync(
            "/api/market-analysis/ai-input-preview", request);
        var preview = await previewResponse.Content.ReadFromJsonAsync<IctMarketAiInputPreviewResponse>(JsonOptions);
        var exact = preview!.StructuredInput.GetRawText();

        previewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        preview.Sources.Select(value => value.RootSymbol).Should().BeEquivalentTo(["NQ", "ES", "YM"]);
        preview.Sources.Should().OnlyContain(value => value.IctAnalysisRunId != Guid.Empty);
        preview.FeatureCount.Should().BeGreaterThan(0);
        preview.AiInputHash.Should().HaveLength(64);
        exact.Should().NotContainEquivalentOf("scenarioOutcome");
        exact.Should().NotContainEquivalentOf("targetHit");
        exact.Should().NotContainEquivalentOf("maximumFavorable");
        exact.Should().NotContainEquivalentOf("maximumAdverse");
        exact.Should().NotContainEquivalentOf("evidenceJson");
        exact.Should().NotContainEquivalentOf("apiKey");
        exact.Should().NotContainEquivalentOf("databento");

        var queueResponse = await owner.PostAsJsonAsync("/api/market-analysis/ai-analyses", request);
        var queued = await queueResponse.Content.ReadFromJsonAsync<IctMarketAiQueueResponse>(JsonOptions);
        await using (var scope = factory.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<IIctMarketAiJobProcessor>()
                .ProcessNextAsync("integration-market-ai", default)).Should().BeTrue();
        var details = await owner.GetFromJsonAsync<IctMarketAiAnalysisDetailsResponse>(
            $"/api/market-analysis/ai-analyses/{queued!.Analysis.Id:D}", JsonOptions);
        var evidence = await owner.GetFromJsonAsync<IctMarketAiEvidenceResponse>(
            $"/api/market-analysis/ai-analyses/{queued.Analysis.Id:D}/evidence", JsonOptions);

        queueResponse.StatusCode.Should().Be(HttpStatusCode.Accepted);
        details!.Summary.Status.Should().Be(ContractAiStatus.Completed);
        details.Summary.NqDecision.Should().Be("no_trade");
        details.Output!.Instruments.Should().HaveCount(3).And.OnlyContain(value => value.Decision == "no_trade");
        details.Sources.Should().HaveCount(3);
        details.InputTokens.Should().Be(800);
        evidence!.Features.Should().NotBeEmpty();
        provider.Requests.Should().ContainSingle();

        var reusedResponse = await owner.PostAsJsonAsync("/api/market-analysis/ai-analyses", request);
        var reused = await reusedResponse.Content.ReadFromJsonAsync<IctMarketAiQueueResponse>(JsonOptions);
        reusedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        reused!.CreatedNewRun.Should().BeFalse();
        reused.Analysis.Id.Should().Be(details.Summary.Id);

        using var other = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(other,
            AuthenticationAndOwnershipTests.UniqueEmail());
        (await other.GetAsync($"/api/market-analysis/ai-analyses/{details.Summary.Id:D}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
            var product = await db.FindFuturesProductAsync("NQ", false, default);
            var bar = (await db.ListMarketBarsAsync(product!.Id, null, DomainTimeframe.OneMinute,
                From, AsOf, 500, default))[10];
            await scope.ServiceProvider.GetRequiredService<IIctAnalysisStalenessService>()
                .MarkOverlappingRunsStaleAsync(bar, AsOf.AddHours(1), default);
        }
        var stale = await owner.GetFromJsonAsync<IctMarketAiAnalysisDetailsResponse>(
            $"/api/market-analysis/ai-analyses/{details.Summary.Id:D}", JsonOptions);
        stale!.Summary.IsStale.Should().BeTrue();
        stale.Summary.IsCurrent.Should().BeFalse();
    }

    [Fact]
    public async Task SemanticRepairIsLimitedToOneAndInvalidSecondOutputFails()
    {
        var provider = new DeterministicMarketAiProvider { Mode = ProviderMode.InvalidThenValid };
        using var factory = fixture.CreateApiFactory(marketAiEnabled: true,
            marketDataAiUseApproved: true, marketAiProvider: provider,
            syntheticMarketDataEnabled: true);
        using var client = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await EnsureSyntheticMarketDataAsync(client, factory);
        foreach (var symbol in new[] { "NQ", "ES", "YM" })
        {
            var run = await QueueIctAsync(client, symbol); await ProcessIctAsync(factory, run.Id);
        }
        var request = new IctMarketAiRequest { AsOfUtc = AsOf };
        var queued = (await (await client.PostAsJsonAsync("/api/market-analysis/ai-analyses", request))
            .Content.ReadFromJsonAsync<IctMarketAiQueueResponse>(JsonOptions))!;
        await ProcessMarketAiAsync(factory);
        var repaired = await client.GetFromJsonAsync<IctMarketAiAnalysisDetailsResponse>(
            $"/api/market-analysis/ai-analyses/{queued.Analysis.Id:D}", JsonOptions);

        repaired!.Summary.Status.Should().Be(ContractAiStatus.Completed);
        repaired.WasSemanticRepairUsed.Should().BeTrue();
        provider.Requests.Should().HaveCount(2);
        provider.Requests[1].IsSemanticRepair.Should().BeTrue();
        provider.Requests[1].SemanticValidationErrors.Should().NotBeEmpty();

        provider.Mode = ProviderMode.AlwaysInvalid;
        var failedQueue = (await (await client.PostAsJsonAsync("/api/market-analysis/ai-analyses",
            request with { ForceNewAnalysis = true })).Content
            .ReadFromJsonAsync<IctMarketAiQueueResponse>(JsonOptions))!;
        await ProcessMarketAiAsync(factory);
        var failed = await client.GetFromJsonAsync<IctMarketAiAnalysisDetailsResponse>(
            $"/api/market-analysis/ai-analyses/{failedQueue.Analysis.Id:D}", JsonOptions);
        failed!.Summary.Status.Should().Be(ContractAiStatus.Failed);
        failed.Summary.ErrorCode.Should().Be("AI_SEMANTIC_VALIDATION_FAILED");
        failed.Output.Should().BeNull();
        provider.Requests.Should().HaveCount(4);
    }

    private static async Task EnsureSyntheticMarketDataAsync(HttpClient client,
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
            var product = await db.FindFuturesProductAsync("NQ", false, default);
            if (product is not null && (await db.ListMarketBarsAsync(product.Id, null,
                    DomainTimeframe.OneMinute, From, AsOf, 1, default)).Count > 0) return;
        }
        (await client.PostAsync("/api/market-data/synthetic-fixture", null)).StatusCode
            .Should().Be(HttpStatusCode.Accepted);
        await using var processScope = factory.Services.CreateAsyncScope();
        (await processScope.ServiceProvider.GetRequiredService<IMarketDataJobProcessor>()
            .ProcessNextAsync("market-ai-fixture", default)).Should().BeTrue();
    }

    private static async Task<IctAnalysisRunResponse> QueueIctAsync(HttpClient client, string symbol)
    {
        var response = await client.PostAsJsonAsync("/api/ict/analyses", new RequestIctAnalysis
        {
            Symbol = symbol, From = From, To = AsOf, BaseTimeframe = MarketTimeframe.OneMinute,
            ConfigurationVersion = "ict-v1",
        });
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Accepted, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<IctAnalysisRunResponse>(JsonOptions))!;
    }

    private static async Task ProcessIctAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid targetId)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ITradingCoachDbContext>();
            var current = await db.FindIctAnalysisRunAsync(targetId, false, default);
            if (current?.Status is TradingCoach.Domain.Enums.IctAnalysisRunStatus.Completed
                or TradingCoach.Domain.Enums.IctAnalysisRunStatus.CompletedWithWarnings) return;
            await scope.ServiceProvider.GetRequiredService<IIctAnalysisJobProcessor>()
                .ProcessNextAsync("market-ai-ict", default);
        }
        throw new InvalidOperationException("Deterministic ICT analysis did not complete.");
    }

    private static async Task ProcessMarketAiAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IIctMarketAiJobProcessor>()
            .ProcessNextAsync("market-ai-repair", default)).Should().BeTrue();
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter()); return options;
    }

    private sealed class DeterministicMarketAiProvider : IIctMarketAnalysisAiProvider
    {
        public ProviderMode Mode { get; set; }
        public List<IctMarketAnalysisAiProviderRequest> Requests { get; } = [];
        public Task<IctMarketAnalysisAiProviderResult> AnalyzeAsync(
            IctMarketAnalysisAiProviderRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var input = JsonSerializer.Deserialize<IctDailyMarketAnalysisInput>(request.StructuredInputJson,
                JsonOptions)!;
            var output = new IctMarketAiOutput
            {
                SchemaVersion = request.OutputSchemaVersion, AsOfUtc = input.AsOfUtc,
                MarketCondition = "mixed", CrossMarketSummary = "No eligible scenario is selected.",
                CrossMarket = new() { OverallAlignment = input.CrossMarket.OverallHtfAlignment,
                    SmtPresent = false, Summary = "Only supplied deterministic evidence was considered." },
                Instruments = new[] { input.Nq, input.Es, input.Ym }.Select(value =>
                    new IctMarketAiInstrumentOutput { Symbol = value.RootSymbol,
                        Bias = value.DataComplete ? "neutral" : "insufficient_data", Decision = "no_trade",
                        MarketSummary = "No eligible deterministic setup is selected at this as-of timestamp.",
                        NoTradeConditions = ["No eligible deterministic scenario was selected."], }).ToArray(),
                GlobalWarnings = [],
            };
            if (Mode == ProviderMode.AlwaysInvalid
                || Mode == ProviderMode.InvalidThenValid && !request.IsSemanticRepair)
            {
                output = output with { Instruments = [output.Instruments[0] with
                {
                    SupportingFeatureIds = [Guid.NewGuid()],
                }, output.Instruments[1], output.Instruments[2]] };
            }
            return Task.FromResult(new IctMarketAnalysisAiProviderResult("Fake", "fake-response",
                "fake-request", request.Model, "completed", JsonSerializer.Serialize(output, JsonOptions),
                new(800, 300, 100, 50), new Dictionary<string, string>()));
        }
    }

    private enum ProviderMode { Valid, InvalidThenValid, AlwaysInvalid }
}
