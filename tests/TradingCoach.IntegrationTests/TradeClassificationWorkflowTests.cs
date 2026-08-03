using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.WeeklyReviews;
using TradingCoach.Domain.Entities;
using DomainEnums = TradingCoach.Domain.Enums;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class TradeClassificationWorkflowTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task ClassificationFreezeAuditConcurrencyAndOwnershipAreEnforced()
    {
        using var owner = fixture.CreateApiClient(); using var outsider = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(owner, AuthenticationAndOwnershipTests.UniqueEmail());
        await AuthenticationAndOwnershipTests.AuthenticateAsync(outsider, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(owner, $"classification-{Guid.NewGuid():N}");
        var trade = await CreateTradeAsync(owner, account.Id);
        var setup = await CreateSetupAsync(owner, $"Opening drive {Guid.NewGuid():N}");
        var mistake = await CreateMistakeAsync(owner, $"FOMO {Guid.NewGuid():N}");
        var tag = await CreateTagAsync(owner, $"A+ {Guid.NewGuid():N}");
        var loaded = await owner.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{trade.Id:D}/classification");

        var updatedResponse = await owner.PutAsJsonAsync($"/api/trades/{trade.Id:D}/classification",
            Classification(loaded!, loaded!.ConcurrencyToken, setup.Id, tag.Id, mistake.Id, TradeReviewStatus.Reviewed));
        var updated = await updatedResponse.Content.ReadFromJsonAsync<TradeClassificationResponse>();
        updatedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        updated!.SetupName.Should().Be(setup.Name);
        updated.Tags.Should().ContainSingle(value => value.Id == tag.Id);
        updated.Mistakes.Should().ContainSingle(value => value.Id == mistake.Id);
        updated.ConcurrencyToken.Should().NotBe(loaded.ConcurrencyToken);

        var staleResponse = await owner.PutAsJsonAsync($"/api/trades/{trade.Id:D}/classification",
            Classification(updated, loaded.ConcurrencyToken, setup.Id, tag.Id, mistake.Id, TradeReviewStatus.Reviewed));
        staleResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await staleResponse.Content.ReadAsStringAsync()).Should().Contain("TRADE_CONCURRENCY_CONFLICT");

        var freezeResponse = await owner.PostAsJsonAsync($"/api/trades/{trade.Id:D}/freeze",
            new FreezeTradeRequest { ExpectedConcurrencyToken = updated.ConcurrencyToken });
        var frozen = await freezeResponse.Content.ReadFromJsonAsync<TradeClassificationResponse>();
        freezeResponse.EnsureSuccessStatusCode(); frozen!.ReviewStatus.Should().Be(TradeReviewStatus.Frozen);
        var frozenEdit = await owner.PutAsJsonAsync($"/api/trades/{trade.Id:D}/classification",
            Classification(frozen, frozen.ConcurrencyToken, setup.Id, tag.Id, mistake.Id, TradeReviewStatus.Reviewed));
        frozenEdit.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var unfreeze = await owner.PostAsJsonAsync($"/api/trades/{trade.Id:D}/unfreeze",
            new UnfreezeTradeRequest { Reason = "Correcting a journal classification after review", ExpectedConcurrencyToken = frozen.ConcurrencyToken });
        var unfrozen = await unfreeze.Content.ReadFromJsonAsync<TradeClassificationResponse>();
        unfreeze.EnsureSuccessStatusCode(); unfrozen!.ReviewStatus.Should().Be(TradeReviewStatus.Reviewed);
        unfrozen.FrozenAt.Should().BeNull();

        var audit = await owner.GetFromJsonAsync<IReadOnlyList<TradeAuditEntryResponse>>($"/api/trades/{trade.Id:D}/audit");
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.ClassificationUpdated);
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.TradeFrozen);
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.TradeUnfrozen && value.Reason != null);
        (await outsider.GetAsync($"/api/trades/{trade.Id:D}/classification")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await outsider.GetAsync($"/api/trades/{trade.Id:D}/audit")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task JournalEditAndSoftDeleteCreateAuditAndRotateToken()
    {
        using var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, $"journal-{Guid.NewGuid():N}");
        var trade = await CreateTradeAsync(client, account.Id);
        var add = await client.PostAsJsonAsync($"/api/trades/{trade.Id:D}/journal-entries", new AddTradeJournalEntryRequest
        { EntryType = JournalEntryType.PostTrade, Emotion = TraderEmotion.Calm, ConfidenceScore = 7, DisciplineScore = 8, Content = "Initial reflection" });
        var entry = await add.Content.ReadFromJsonAsync<TradeJournalEntryResponse>(); add.EnsureSuccessStatusCode();
        var classification = await client.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{trade.Id:D}/classification");
        var edit = await client.PutAsJsonAsync($"/api/trades/{trade.Id:D}/journal-entries/{entry!.Id:D}",
            new UpdateTradeJournalEntryRequest { EntryType = JournalEntryType.PostTrade, Emotion = TraderEmotion.Impatient,
                ConfidenceScore = 6, DisciplineScore = 5, Content = "Updated reflection", ExpectedConcurrencyToken = classification!.ConcurrencyToken });
        edit.EnsureSuccessStatusCode();
        classification = await client.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{trade.Id:D}/classification");
        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/trades/{trade.Id:D}/journal-entries/{entry.Id:D}")
        { Content = JsonContent.Create(new DeleteTradeJournalEntryRequest { ExpectedConcurrencyToken = classification!.ConcurrencyToken }) };
        var delete = await client.SendAsync(deleteRequest); delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var current = await client.GetFromJsonAsync<TradeResponse>($"/api/trades/{trade.Id:D}");
        current!.JournalEntries.Should().BeEmpty();
        var audit = await client.GetFromJsonAsync<IReadOnlyList<TradeAuditEntryResponse>>($"/api/trades/{trade.Id:D}/audit");
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.JournalEntryAdded);
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.JournalEntryUpdated);
        audit.Should().Contain(value => value.ChangeType == TradeChangeType.JournalEntryDeleted);
    }

    [Fact]
    public async Task SeparateDbContextsDetectMetadataConcurrencyConflict()
    {
        using var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, $"db-concurrency-{Guid.NewGuid():N}");
        var response = await CreateTradeAsync(client, account.Id);
        var user = await client.GetFromJsonAsync<TradingCoach.Contracts.Authentication.CurrentUserResponse>("/api/auth/me");
        await using var first = fixture.CreateDbContext(); await using var second = fixture.CreateDbContext();
        var firstTrade = await first.Trades.SingleAsync(value => value.Id == response.Id);
        var secondTrade = await second.Trades.SingleAsync(value => value.Id == response.Id);
        firstTrade.ApplyClassification(null, null, DomainEnums.TradingSession.London, DomainEnums.MarketBias.Neutral,
            false, null, null, null, null, null, DomainEnums.TradeReviewStatus.InReview, user!.Id, DateTimeOffset.UtcNow);
        secondTrade.ApplyClassification(null, null, DomainEnums.TradingSession.NewYorkAm, DomainEnums.MarketBias.Bullish,
            true, null, null, null, null, null, DomainEnums.TradeReviewStatus.InReview, user.Id, DateTimeOffset.UtcNow);
        await first.SaveChangesAsync();
        var act = () => second.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task ClassificationMarksPersistedReviewStaleAndRecalculationClearsIt()
    {
        using var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, $"stale-{Guid.NewGuid():N}");
        var csv = $"Symbol,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\nNQ,Buy,1,20000,2026-07-31T13:30:00Z,{Guid.NewGuid():N},1,0.25\nNQ,Sell,1,20010,2026-07-31T13:31:00Z,{Guid.NewGuid():N},1,0.25";
        using (var content = AuthenticationAndOwnershipTests.CsvContent(csv, "classification-stale.csv"))
            (await client.PostAsync($"/api/trading-accounts/{account.Id:D}/imports/tradovate", content)).EnsureSuccessStatusCode();
        var trades = await client.GetFromJsonAsync<PagedResponse<TradeResponse>>($"/api/trades?tradingAccountId={account.Id:D}");
        var trade = trades!.Items.Single(value => value.Status == TradeStatus.Closed);
        var generatedResponse = await client.PostAsJsonAsync($"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            new GenerateWeeklyReviewRequest { WeekStartDate = new DateOnly(2026, 7, 27), TimeZoneId = "UTC" });
        var generated = await generatedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>(); generatedResponse.EnsureSuccessStatusCode();
        var originalHash = generated!.Review.InputHash; var originalSnapshots = generated.Review.Trades.Count;
        var setup = await CreateSetupAsync(client, $"Stale setup {Guid.NewGuid():N}");
        var classification = await client.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{trade.Id:D}/classification");
        var update = Classification(classification!, classification!.ConcurrencyToken, setup.Id, null, null, TradeReviewStatus.InReview);
        update = update with { Session = TradingSession.NewYorkAm };
        (await client.PutAsJsonAsync($"/api/trades/{trade.Id:D}/classification", update)).EnsureSuccessStatusCode();
        var stale = await client.GetFromJsonAsync<WeeklyReviewDetailsResponse>($"/api/trading-accounts/{account.Id:D}/weekly-reviews/{generated.Review.Summary.Id:D}");
        stale!.Summary.IsStale.Should().BeTrue();
        stale.Trades.Should().HaveCount(originalSnapshots);
        stale.InputHash.Should().Be(originalHash);
        var recalculatedResponse = await client.PostAsJsonAsync($"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            new GenerateWeeklyReviewRequest { WeekStartDate = new DateOnly(2026, 7, 27), TimeZoneId = "UTC", ForceRecalculate = true });
        var recalculated = await recalculatedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>();
        recalculatedResponse.EnsureSuccessStatusCode();
        recalculated!.Review.Summary.IsStale.Should().BeFalse();
        recalculated.Review.InputHash.Should().NotBe(originalHash);
        recalculated.Review.Trades.Should().HaveCount(originalSnapshots);
    }

    [Fact]
    public async Task ArchivedSetupRemainsHistoricalAndOwnershipAndUniquenessAreEnforced()
    {
        using var owner = fixture.CreateApiClient(); using var other = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(owner, AuthenticationAndOwnershipTests.UniqueEmail());
        await AuthenticationAndOwnershipTests.AuthenticateAsync(other, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(owner, $"archive-{Guid.NewGuid():N}");
        var otherAccount = await AuthenticationAndOwnershipTests.CreateAccountAsync(other, $"archive-other-{Guid.NewGuid():N}");
        var first = await CreateTradeAsync(owner, account.Id); var second = await CreateTradeAsync(owner, account.Id);
        var foreignTrade = await CreateTradeAsync(other, otherAccount.Id);
        var setup = await CreateSetupAsync(owner, $"Archive setup {Guid.NewGuid():N}");
        var firstClassification = await owner.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{first.Id:D}/classification");
        (await owner.PutAsJsonAsync($"/api/trades/{first.Id:D}/classification",
            Classification(firstClassification!, firstClassification!.ConcurrencyToken, setup.Id, null, null, TradeReviewStatus.InReview))).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync($"/api/trading-setups/{setup.Id:D}/archive", new { })).EnsureSuccessStatusCode();
        var historical = await owner.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{first.Id:D}/classification");
        historical!.SetupName.Should().Be(setup.Name);
        var secondClassification = await owner.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{second.Id:D}/classification");
        (await owner.PutAsJsonAsync($"/api/trades/{second.Id:D}/classification",
            Classification(secondClassification!, secondClassification!.ConcurrencyToken, setup.Id, null, null, TradeReviewStatus.InReview))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var foreignClassification = await other.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{foreignTrade.Id:D}/classification");
        (await other.PutAsJsonAsync($"/api/trades/{foreignTrade.Id:D}/classification",
            Classification(foreignClassification!, foreignClassification!.ConcurrencyToken, setup.Id, null, null, TradeReviewStatus.InReview))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await owner.PostAsJsonAsync("/api/trading-setups", new SaveTradingSetupRequest { Name = $"  {setup.Name.ToLowerInvariant()}  " })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await other.PostAsJsonAsync("/api/trading-setups", new SaveTradingSetupRequest { Name = setup.Name })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task BulkClassificationReportsPerItemConcurrencyConflict()
    {
        using var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client, AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, $"bulk-{Guid.NewGuid():N}");
        var first = await CreateTradeAsync(client, account.Id); var second = await CreateTradeAsync(client, account.Id);
        var firstLoaded = await client.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{first.Id:D}/classification");
        var secondLoaded = await client.GetFromJsonAsync<TradeClassificationResponse>($"/api/trades/{second.Id:D}/classification");
        (await client.PutAsJsonAsync($"/api/trades/{first.Id:D}/classification",
            Classification(firstLoaded!, firstLoaded!.ConcurrencyToken, null, null, null, TradeReviewStatus.InReview))).EnsureSuccessStatusCode();
        var response = await client.PostAsJsonAsync("/api/trades/bulk-classification", new BulkClassificationRequest
        {
            Operation = BulkClassificationOperation.AssignSession,
            Value = "London",
            Items =
            [
                new() { TradeId = first.Id, ExpectedConcurrencyToken = firstLoaded.ConcurrencyToken },
                new() { TradeId = second.Id, ExpectedConcurrencyToken = secondLoaded!.ConcurrencyToken },
            ],
        });
        var result = await response.Content.ReadFromJsonAsync<BulkClassificationResponse>();
        response.EnsureSuccessStatusCode();
        result!.Items.Single(value => value.TradeId == first.Id).Code.Should().Be("TRADE_CONCURRENCY_CONFLICT");
        result.Items.Single(value => value.TradeId == second.Id).Succeeded.Should().BeTrue();
    }

    private static async Task<TradeResponse> CreateTradeAsync(HttpClient client, Guid accountId)
    {
        var response = await client.PostAsJsonAsync("/api/trades", new CreateTradeRequest
        { TradingAccountId = accountId, Instrument = "NQ", ContractSymbol = "NQU6", Direction = TradeDirection.Long,
          OpenedAt = DateTimeOffset.UtcNow, Session = TradingSession.Unknown, HigherTimeframeBias = MarketBias.Unknown });
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TradeResponse>())!;
    }
    private static async Task<TradingSetupResponse> CreateSetupAsync(HttpClient client, string name)
    { var response = await client.PostAsJsonAsync("/api/trading-setups", new SaveTradingSetupRequest { Name = name }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TradingSetupResponse>())!; }
    private static async Task<TradingMistakeResponse> CreateMistakeAsync(HttpClient client, string name)
    { var response = await client.PostAsJsonAsync("/api/trading-mistakes", new SaveTradingMistakeRequest { Name = name, Category = MistakeCategory.Fomo, DefaultSeverity = MistakeSeverity.High }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TradingMistakeResponse>())!; }
    private static async Task<TradeTagResponse> CreateTagAsync(HttpClient client, string name)
    { var response = await client.PostAsJsonAsync("/api/tags", new SaveTagRequest { Name = name }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<TradeTagResponse>())!; }
    private static UpdateTradeClassificationRequest Classification(TradeClassificationResponse value, string token,
        Guid? setup, Guid? tag, Guid? mistake, TradeReviewStatus status) => new()
    { TradingSetupId = setup, Session = TradingSession.NewYorkAm, HigherTimeframeBias = MarketBias.Bullish,
      FollowedTradingPlan = true, PlannedRiskAmount = 100m, InitialStopPrice = 19990m, PlannedTargetPrice = 20020m,
      Notes = "Reviewed journal notes", ClassificationNotes = "A valid setup", ReviewStatus = status,
      TagIds = tag is null ? [] : [tag.Value], Mistakes = mistake is null ? [] : [new TradeMistakeAssignmentRequest
      { TradingMistakeId = mistake.Value, Severity = MistakeSeverity.High, Notes = "Entered early" }], ExpectedConcurrencyToken = token };
}
