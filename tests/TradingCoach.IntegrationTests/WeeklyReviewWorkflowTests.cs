using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.WeeklyReviews;
using TradingCoach.Domain.Entities;
using DomainDimension = TradingCoach.Domain.Enums.WeeklyBreakdownDimension;
using DomainFindingSource = TradingCoach.Domain.Enums.FindingSource;
using DomainFindingSeverity = TradingCoach.Domain.Enums.FindingSeverity;
using DomainFindingType = TradingCoach.Domain.Enums.WeeklyFindingType;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class WeeklyReviewWorkflowTests(PostgreSqlFixture fixture)
{
    private static readonly DateOnly WeekStart = new(2026, 7, 20);

    [Fact]
    public async Task GeneratesCompleteReviewWithReconciledBreakdownsAndEquity()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Weekly statistics");
        await ImportThreeTradeWeekAsync(client, account.Id);

        var response = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var result = await response.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        result!.Recalculated.Should().BeFalse();
        result.Review.Summary.Status.Should().Be(WeeklyReviewStatus.StatisticsCompleted);
        result.Review.Summary.TradeCount.Should().Be(3);
        result.Review.WinningTradeCount.Should().Be(1);
        result.Review.LosingTradeCount.Should().Be(1);
        result.Review.BreakevenTradeCount.Should().Be(1);
        result.Review.GrossProfit.Should().Be(100m);
        result.Review.GrossLoss.Should().Be(40m);
        result.Review.Summary.NetProfitLoss.Should().Be(60m);
        result.Review.Summary.WinRate.Should().Be(0.333333m);
        result.Review.Summary.MaximumDrawdown.Should().Be(40m);
        result.Review.MaximumDrawdownPercent.Should().BeNull();
        result.Review.EquityCurve.Select(point => point.CumulativeNetProfitLoss).Should().Equal(100m, 60m, 60m);
        foreach (var dimension in Enum.GetValues<WeeklyBreakdownDimension>())
        {
            result.Review.Breakdowns.Where(item => item.Dimension == dimension)
                .Sum(item => item.NetProfitLoss).Should().Be(60m);
        }

        result.Review.Findings.Should().OnlyContain(finding =>
            finding.Source == FindingSource.StatisticsEngine && finding.SupportingTradeIds.Count > 0);
    }

    [Fact]
    public async Task UnchangedInputIsReusedAndJournalChangeRebuildsSnapshotWithoutDuplicates()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Review recalculation");
        await ImportThreeTradeWeekAsync(client, account.Id);
        var firstResponse = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var first = (await firstResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!;

        var unchangedResponse = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var unchanged = (await unchangedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!;

        unchangedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        unchanged.Recalculated.Should().BeFalse();
        unchanged.Review.Summary.Id.Should().Be(first.Review.Summary.Id);
        unchanged.Review.InputHash.Should().Be(first.Review.InputHash);

        await using (var manualFindingContext = fixture.CreateDbContext())
        {
            manualFindingContext.WeeklyReviewFindings.Add(new WeeklyReviewFinding(
                first.Review.Summary.Id,
                DomainFindingType.Recommendation,
                DomainFindingSeverity.Low,
                DomainFindingSource.Manual,
                "Manual note",
                "Preserve this note during statistics recalculation.",
                null,
                DateTimeOffset.UtcNow));
            await manualFindingContext.SaveChangesAsync();
        }

        var sourceTrade = first.Review.Trades[0];
        var journalResponse = await client.PostAsJsonAsync(
            $"/api/trades/{sourceTrade.TradeId:D}/journal-entries",
            new AddTradeJournalEntryRequest
            {
                EntryType = JournalEntryType.PostTrade,
                Emotion = TraderEmotion.Fomo,
                DisciplineScore = 4,
                Content = "Post-trade review for recalculation.",
            });
        journalResponse.EnsureSuccessStatusCode();

        var changedResponse = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var changed = (await changedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!;

        var changedBody = await changedResponse.Content.ReadAsStringAsync();
        changedResponse.StatusCode.Should().Be(HttpStatusCode.OK, "API response: {0}", changedBody);
        changed.Recalculated.Should().BeTrue();
        changed.Review.InputHash.Should().NotBe(first.Review.InputHash);
        changed.Review.Trades.Should().HaveCount(3);
        changed.Review.Trades.Single(trade => trade.TradeId == sourceTrade.TradeId)
            .PrimaryEmotion.Should().Be(TraderEmotion.Fomo);
        changed.Review.Findings.Should().ContainSingle(finding => finding.Source == FindingSource.Manual);

        await using var dbContext = fixture.CreateDbContext();
        (await dbContext.WeeklyReviewTradeSnapshots.CountAsync(item => item.WeeklyReviewId == first.Review.Summary.Id))
            .Should().Be(3);
        var duplicateBreakdowns = await dbContext.WeeklyReviewBreakdowns
            .Where(item => item.WeeklyReviewId == first.Review.Summary.Id)
            .GroupBy(item => new { item.Dimension, item.Key })
            .AnyAsync(group => group.Count() > 1);
        duplicateBreakdowns.Should().BeFalse();
    }

    [Fact]
    public async Task CompletedSnapshotDoesNotChangeUntilExplicitRecalculation()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Stable snapshot");
        await ImportThreeTradeWeekAsync(client, account.Id);
        var generatedResponse = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var generated = (await generatedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!;
        var snapshot = generated.Review.Trades[0];

        await client.PostAsJsonAsync(
            $"/api/trades/{snapshot.TradeId:D}/journal-entries",
            new AddTradeJournalEntryRequest
            {
                EntryType = JournalEntryType.PostTrade,
                Emotion = TraderEmotion.Revenge,
                DisciplineScore = 2,
                Content = "Source trade changed after snapshot.",
            });
        var details = await client.GetFromJsonAsync<WeeklyReviewDetailsResponse>(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{generated.Review.Summary.Id:D}");

        details!.Trades.Single(trade => trade.TradeId == snapshot.TradeId).PrimaryEmotion
            .Should().Be(snapshot.PrimaryEmotion);
    }

    [Fact]
    public async Task WeeklyReviewEndpointsEnforceAuthenticationAndOwnershipWithNotFound()
    {
        using var anonymous = fixture.CreateApiClient();
        var unauthorized = await anonymous.PostAsJsonAsync(
            $"/api/trading-accounts/{Guid.NewGuid():D}/weekly-reviews",
            Request());
        unauthorized.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var userA = await CreateAuthenticatedClientAsync();
        using var userB = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(userA, "Private weekly review");
        await ImportThreeTradeWeekAsync(userA, account.Id);
        var generatedResponse = await userA.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var review = (await generatedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!.Review;

        var paths = new[]
        {
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{review.Summary.Id:D}",
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{review.Summary.Id:D}/trades",
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{review.Summary.Id:D}/breakdowns",
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{review.Summary.Id:D}/equity-curve",
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews/{review.Summary.Id:D}/findings",
        };
        foreach (var path in paths)
        {
            (await userB.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var foreignGenerate = await userB.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        foreignGenerate.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RealizedAccountingIncludesStartBoundaryAndExcludesExclusiveEnd()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Weekly boundaries");
        var prefix = Guid.NewGuid().ToString("N");
        var csv = $"Symbol,Contract,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\n"
            + $"NQ,NQU6,Buy,1,100,2026-07-20T03:59:00Z,{prefix}-1,0,0\n"
            + $"NQ,NQU6,Sell,1,101,2026-07-20T04:00:00Z,{prefix}-2,0,0\n"
            + $"NQ,NQU6,Buy,1,100,2026-07-26T23:00:00Z,{prefix}-3,0,0\n"
            + $"NQ,NQU6,Sell,1,101,2026-07-27T04:00:00Z,{prefix}-4,0,0";
        using var content = AuthenticationAndOwnershipTests.CsvContent(csv, $"boundaries-{prefix}.csv");
        (await client.PostAsync($"/api/trading-accounts/{account.Id:D}/imports/tradovate", content))
            .EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var review = (await response.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!.Review;

        review.Summary.TradeCount.Should().Be(1);
        review.Trades.Single().ClosedAt.Should().Be(new DateTimeOffset(2026, 7, 20, 4, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task GenerationRejectsInvalidZoneNonMondayAndIncompleteWeek()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Review validation");

        var invalidZone = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            new GenerateWeeklyReviewRequest { WeekStartDate = WeekStart, TimeZoneId = "Not/AZone" });
        var nonMonday = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            new GenerateWeeklyReviewRequest { WeekStartDate = WeekStart.AddDays(1), TimeZoneId = "UTC" });
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var incomplete = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            new GenerateWeeklyReviewRequest { WeekStartDate = currentMonday, TimeZoneId = "UTC" });

        invalidZone.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        nonMonday.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        incomplete.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostgreSqlEnforcesReviewBreakdownAndEquityUniqueness()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Weekly constraints");
        await ImportThreeTradeWeekAsync(client, account.Id);
        var generatedResponse = await client.PostAsJsonAsync(
            $"/api/trading-accounts/{account.Id:D}/weekly-reviews",
            Request());
        var generated = (await generatedResponse.Content.ReadFromJsonAsync<WeeklyReviewGenerationResponse>())!.Review;

        await using (var duplicateReviewContext = fixture.CreateDbContext())
        {
            duplicateReviewContext.WeeklyReviews.Add(new WeeklyReview(
                account.Id,
                WeekStart,
                WeekStart.AddDays(6),
                "America/New_York",
                new DateTimeOffset(2026, 7, 20, 4, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 7, 27, 4, 0, 0, TimeSpan.Zero),
                "weekly-statistics-v1",
                new string('a', 64),
                DateTimeOffset.UtcNow));
            await FluentActions.Awaiting(() => duplicateReviewContext.SaveChangesAsync())
                .Should().ThrowAsync<DbUpdateException>();
        }

        var existingBreakdown = generated.Breakdowns[0];
        await using (var duplicateBreakdownContext = fixture.CreateDbContext())
        {
            duplicateBreakdownContext.WeeklyReviewBreakdowns.Add(new WeeklyReviewBreakdown(
                generated.Summary.Id,
                (DomainDimension)existingBreakdown.Dimension,
                existingBreakdown.Key,
                existingBreakdown.DisplayName,
                0, 0, 0, 0, 0m, 0m, 0m, null, null, null, null, null, null,
                DateTimeOffset.UtcNow));
            await FluentActions.Awaiting(() => duplicateBreakdownContext.SaveChangesAsync())
                .Should().ThrowAsync<DbUpdateException>();
        }

        var point = generated.EquityCurve[0];
        await using (var duplicateEquityContext = fixture.CreateDbContext())
        {
            duplicateEquityContext.WeeklyReviewEquityPoints.Add(new WeeklyReviewEquityPoint(
                generated.Summary.Id,
                point.WeeklyReviewTradeSnapshotId,
                point.Sequence,
                point.Timestamp,
                point.TradeNetProfitLoss,
                point.CumulativeNetProfitLoss,
                point.RunningPeak,
                point.Drawdown,
                point.DrawdownPercent,
                DateTimeOffset.UtcNow));
            await FluentActions.Awaiting(() => duplicateEquityContext.SaveChangesAsync())
                .Should().ThrowAsync<DbUpdateException>();
        }
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(
            client,
            AuthenticationAndOwnershipTests.UniqueEmail());
        return client;
    }

    private static GenerateWeeklyReviewRequest Request() => new()
    {
        WeekStartDate = WeekStart,
        TimeZoneId = "America/New_York",
    };

    private static async Task ImportThreeTradeWeekAsync(HttpClient client, Guid accountId)
    {
        var prefix = Guid.NewGuid().ToString("N");
        var csv = $"Symbol,Contract,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\n"
            + $"NQ,NQU6,Buy,1,100,2026-07-21T13:30:00Z,{prefix}-1,0,0\n"
            + $"NQ,NQU6,Sell,1,105,2026-07-21T13:31:00Z,{prefix}-2,0,0\n"
            + $"NQ,NQU6,Buy,1,100,2026-07-22T13:30:00Z,{prefix}-3,0,0\n"
            + $"NQ,NQU6,Sell,1,98,2026-07-22T13:31:00Z,{prefix}-4,0,0\n"
            + $"NQ,NQU6,Buy,1,100,2026-07-23T13:30:00Z,{prefix}-5,0,0\n"
            + $"NQ,NQU6,Sell,1,100,2026-07-23T13:31:00Z,{prefix}-6,0,0";
        using var content = AuthenticationAndOwnershipTests.CsvContent(csv, $"weekly-{prefix}.csv");
        var response = await client.PostAsync(
            $"/api/trading-accounts/{accountId:D}/imports/tradovate",
            content);
        response.EnsureSuccessStatusCode();
    }
}
