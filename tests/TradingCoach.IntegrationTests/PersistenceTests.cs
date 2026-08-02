using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.Identity;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PersistenceTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 7, 31, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task InitialMigrationIsApplied()
    {
        await using var dbContext = fixture.CreateDbContext();

        var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();
        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync();

        pendingMigrations.Should().BeEmpty();
        appliedMigrations.Should().Contain(migration =>
            migration.EndsWith("InitialTradingJournalSchema", StringComparison.Ordinal));
        appliedMigrations.Should().Contain(migration =>
            migration.EndsWith("AddIdentityAndBrokerImportWorkflow", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TradingAccountCanBePersistedAndRetrieved()
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = CreateAccount(dbContext);

        dbContext.TradingAccounts.Add(account);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var persisted = await dbContext.TradingAccounts.SingleAsync(candidate => candidate.Id == account.Id);
        persisted.Name.Should().Be(account.Name);
        persisted.Currency.Should().Be("USD");
    }

    [Fact]
    public async Task TradeWithExecutionCanBePersistedAndRetrieved()
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = CreateAccount(dbContext);
        var trade = CreateTrade(account.Id);
        trade.AddExecution(
            new TradeExecution(
                trade.Id,
                "fill-1",
                ExecutionSide.Buy,
                21_345.25m,
                2m,
                Now,
                1.20m,
                0.30m,
                ExecutionType.Entry,
                Now),
            Now);

        dbContext.Add(account);
        dbContext.Add(trade);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var persisted = await dbContext.Trades
            .Include(candidate => candidate.Executions)
            .SingleAsync(candidate => candidate.Id == trade.Id);
        persisted.Executions.Should().ContainSingle();
        persisted.Executions.Single().Price.Should().Be(21_345.25m);
    }

    [Fact]
    public async Task TradeTagCompositeKeyRejectsDuplicatePair()
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = CreateAccount(dbContext);
        var trade = CreateTrade(account.Id);
        var tag = new Tag(account.UserId, "A+ Setup", null, Now);
        dbContext.AddRange(account, trade, tag, new TradeTag(trade.Id, tag.Id, Now));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        dbContext.TradeTags.Add(new TradeTag(trade.Id, tag.Id, Now.AddSeconds(1)));
        var act = () => dbContext.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task TagNameIsUniquePerUserCaseInsensitively()
    {
        await using var dbContext = fixture.CreateDbContext();
        var user = CreateUser();
        dbContext.Users.Add(user);
        var userId = user.Id;
        dbContext.Tags.Add(new Tag(userId, "Patience", null, Now));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        dbContext.Tags.Add(new Tag(userId, "patience", null, Now.AddSeconds(1)));

        var act = () => dbContext.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    private static TradingAccount CreateAccount(TradingCoach.Infrastructure.Persistence.TradingCoachDbContext dbContext)
    {
        var user = CreateUser();
        dbContext.Users.Add(user);
        return new(
            user.Id,
            $"Integration {Guid.NewGuid():N}",
            "Test Broker",
            null,
            AccountType.Demo,
            50_000m,
            null,
            true,
            Now);
    }

    private static ApplicationUser CreateUser() =>
        new()
        {
            UserName = $"integration-{Guid.NewGuid():N}@example.test",
            Email = $"integration-{Guid.NewGuid():N}@example.test",
        };

    private static Trade CreateTrade(Guid accountId) =>
        new(
            accountId,
            "NQ",
            "NQU26",
            TradeDirection.Long,
            Now,
            21_300m,
            21_500m,
            200m,
            TradingSession.NewYorkAm,
            MarketBias.Bullish,
            true,
            "Liquidity sweep",
            null,
            Now);
}
