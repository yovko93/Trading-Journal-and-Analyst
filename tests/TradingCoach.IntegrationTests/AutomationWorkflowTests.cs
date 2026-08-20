using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Authentication;
using TradingCoach.Contracts.Automation;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Notifications;
using TradingCoach.Contracts.TradingAccounts;
using TradingCoach.Domain.Entities;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class AutomationWorkflowTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly DateTimeOffset MondayAfterSchedule =
        new(2026, 8, 24, 12, 15, 0, TimeSpan.Zero);

    [Fact]
    public async Task SettingsDefaultDisabledAndForeignAccountIsRejected()
    {
        using var userA = fixture.CreateApiClient();
        using var userB = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userA,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userB,
            AuthenticationAndOwnershipTests.UniqueEmail());
        var accountA = await AuthenticationAndOwnershipTests.CreateAccountAsync(userA, "Automation owner");

        var defaults = await userA.GetFromJsonAsync<WeeklyAutomationSettingsResponse>(
            "/api/automation/weekly-review/settings", JsonOptions);
        var foreignUpdate = await userB.PutAsJsonAsync("/api/automation/weekly-review/settings",
            Request([accountA.Id], enabled: true));

        defaults!.IsEnabled.Should().BeFalse();
        defaults.TimeZoneId.Should().Be("America/New_York");
        foreignUpdate.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ConcurrentSchedulersCreateOneDurableOccurrence()
    {
        var clock = new FixedClock(MondayAfterSchedule);
        using var factory = fixture.CreateApiFactory(clock: clock);
        using var client = factory.CreateClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(client,
            AuthenticationAndOwnershipTests.UniqueEmail());
        var account = await AuthenticationAndOwnershipTests.CreateAccountAsync(client, "Scheduled account");
        var user = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        var update = await client.PutAsJsonAsync("/api/automation/weekly-review/settings",
            Request([account.Id], enabled: true));
        update.EnsureSuccessStatusCode();

        using var scopeA = factory.Services.CreateScope();
        using var scopeB = factory.Services.CreateScope();
        var results = await Task.WhenAll(
            scopeA.ServiceProvider.GetRequiredService<IWeeklyAutomationScheduler>()
                .ScheduleDueRunsAsync(MondayAfterSchedule, CancellationToken.None),
            scopeB.ServiceProvider.GetRequiredService<IWeeklyAutomationScheduler>()
                .ScheduleDueRunsAsync(MondayAfterSchedule, CancellationToken.None));

        await using var dbContext = fixture.CreateDbContext();
        (await dbContext.ScheduledJobs.CountAsync(value => value.UserId == user!.Id)).Should().Be(1);
        (await dbContext.WeeklyAutomationRuns.CountAsync(value => value.UserId == user!.Id)).Should().Be(1);
        results.Sum().Should().Be(1);
        var run = await dbContext.WeeklyAutomationRuns.SingleAsync(value => value.UserId == user!.Id);
        run.WeekStartDate.Should().Be(new DateOnly(2026, 8, 17));
        run.WeekEndDate.Should().Be(new DateOnly(2026, 8, 23));
    }

    [Fact]
    public async Task ScheduledJobClaimHonorsLeaseAndAllowsExpiredReclaim()
    {
        await using var setup = fixture.CreateDbContext();
        var user = NewUser(); setup.Users.Add(user);
        var job = new ScheduledJob(user.Id, TradingCoach.Domain.Enums.ScheduledJobType.GenerateWeeklyReview,
            new string('b', 64), MondayAfterSchedule, "{}", 3, MondayAfterSchedule);
        setup.ScheduledJobs.Add(job); await setup.SaveChangesAsync();

        await using var firstContext = fixture.CreateDbContext();
        var first = await firstContext.ClaimNextScheduledJobAsync("worker-a", MondayAfterSchedule,
            TimeSpan.FromMinutes(2), CancellationToken.None);
        await using var secondContext = fixture.CreateDbContext();
        var blocked = await secondContext.ClaimNextScheduledJobAsync("worker-b", MondayAfterSchedule.AddMinutes(1),
            TimeSpan.FromMinutes(2), CancellationToken.None);
        var reclaimed = await secondContext.ClaimNextScheduledJobAsync("worker-b", MondayAfterSchedule.AddMinutes(3),
            TimeSpan.FromMinutes(2), CancellationToken.None);

        first!.Id.Should().Be(job.Id);
        blocked.Should().BeNull();
        reclaimed!.Id.Should().Be(job.Id);
        reclaimed.AttemptCount.Should().Be(2);
    }

    [Fact]
    public async Task NotificationApisAreUserScopedAndPersistReadState()
    {
        using var userAClient = fixture.CreateApiClient();
        using var userBClient = fixture.CreateApiClient();
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userAClient,
            AuthenticationAndOwnershipTests.UniqueEmail());
        await AuthenticationAndOwnershipTests.AuthenticateAsync(userBClient,
            AuthenticationAndOwnershipTests.UniqueEmail());
        var userA = await userAClient.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");

        await using (var dbContext = fixture.CreateDbContext())
        {
            dbContext.UserNotifications.Add(new UserNotification(userA!.Id, TradingCoach.Domain.Enums.NotificationType.System,
                TradingCoach.Domain.Enums.NotificationSeverity.Informational, "Automation notice", "Safe message.",
                "/settings/automation/history", null, null, null, MondayAfterSchedule));
            await dbContext.SaveChangesAsync();
        }
        await using var lookup = fixture.CreateDbContext();
        var notificationId = await lookup.UserNotifications.Where(value => value.UserId == userA!.Id)
            .OrderByDescending(value => value.CreatedAt).Select(value => value.Id).FirstAsync();

        var unread = await userAClient.GetFromJsonAsync<UnreadNotificationCountResponse>(
            "/api/notifications/unread-count");
        var hidden = await userBClient.PostAsync($"/api/notifications/{notificationId:D}/read", null);
        var read = await userAClient.PostAsync($"/api/notifications/{notificationId:D}/read", null);
        var after = await userAClient.GetFromJsonAsync<UnreadNotificationCountResponse>(
            "/api/notifications/unread-count");

        unread!.Count.Should().BeGreaterThan(0);
        hidden.StatusCode.Should().Be(HttpStatusCode.NotFound);
        read.StatusCode.Should().Be(HttpStatusCode.OK);
        after!.Count.Should().Be(unread.Count - 1);
    }

    [Fact]
    public async Task MigrationIncludesAutomationSchemaAndModelHasNoPendingChanges()
    {
        await using var dbContext = fixture.CreateDbContext();

        var applied = await dbContext.Database.GetAppliedMigrationsAsync();
        var pendingModelChanges = dbContext.Database.HasPendingModelChanges();

        applied.Should().Contain(value => value.EndsWith(
            "AddWeeklyAutomationAndNotifications", StringComparison.Ordinal));
        pendingModelChanges.Should().BeFalse();
    }

    private static UpdateWeeklyAutomationSettingsRequest Request(
        IReadOnlyList<Guid> accountIds, bool enabled) => new()
    {
        IsEnabled = enabled, TimeZoneId = "America/New_York", RunDay = DayOfWeek.Monday,
        RunTimeLocal = new TimeOnly(8, 0), GenerateStatistics = true, GenerateAiAnalysis = true,
        AiOutputLanguage = TradingCoach.Contracts.Enums.WeeklyReviewAiOutputLanguage.Bulgarian,
        IncludeTradeNotes = true, IncludeJournalExcerpts = true, IncludeMistakeNotes = true,
        SendInAppNotification = true, MaxAutomaticAiAnalysesPerDay = 3,
        TradingAccountIds = accountIds,
    };

    private static TradingCoach.Infrastructure.Identity.ApplicationUser NewUser() => new()
    {
        UserName = $"automation-{Guid.NewGuid():N}@example.test",
        Email = $"automation-{Guid.NewGuid():N}@example.test",
    };

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
