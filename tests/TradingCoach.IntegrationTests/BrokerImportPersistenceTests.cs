using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Infrastructure.Identity;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class BrokerImportPersistenceTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 7, 31, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task ImportedExecutionPersistsWithBatchAndAccountRelationships()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (account, batch) = await CreateAccountAndBatchAsync(dbContext, Hash());
        var imported = CreateImported(batch.Id, account.Id, Hash());
        dbContext.ImportedExecutions.Add(imported);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var persisted = await dbContext.ImportedExecutions
            .Include(execution => execution.ImportBatch)
            .Include(execution => execution.TradingAccount)
            .SingleAsync(execution => execution.Id == imported.Id);

        persisted.ImportBatch.Should().NotBeNull();
        persisted.TradingAccount.Should().NotBeNull();
        persisted.RawDataJson.Should().Contain("\"NQ\"");
    }

    [Fact]
    public async Task FileHashIsUniquePerAccountAndSource()
    {
        await using var dbContext = fixture.CreateDbContext();
        var fileHash = Hash();
        var (account, _) = await CreateAccountAndBatchAsync(dbContext, fileHash);
        dbContext.ImportBatches.Add(ImportBatch.Start(
            account.Id,
            ImportSource.TradovateCsv,
            "renamed.csv",
            fileHash,
            Now));

        var action = () => dbContext.SaveChangesAsync();

        await action.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task SourceExecutionKeyIsUniqueForNonDuplicateRows()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (account, firstBatch) = await CreateAccountAndBatchAsync(dbContext, Hash());
        var sourceKey = Hash();
        dbContext.ImportedExecutions.Add(CreateImported(firstBatch.Id, account.Id, sourceKey));
        await dbContext.SaveChangesAsync();
        var secondBatch = ImportBatch.Start(
            account.Id,
            ImportSource.TradovateCsv,
            "second.csv",
            Hash(),
            Now.AddMinutes(1));
        dbContext.ImportBatches.Add(secondBatch);
        await dbContext.SaveChangesAsync();
        dbContext.ImportedExecutions.Add(CreateImported(secondBatch.Id, account.Id, sourceKey));

        var action = () => dbContext.SaveChangesAsync();

        await action.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task ReversalSourceLinksToBothGeneratedExecutions()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (account, batch) = await CreateAccountAndBatchAsync(dbContext, Hash());
        var imported = CreateImported(batch.Id, account.Id, Hash(), quantity: 5m, side: ExecutionSide.Sell);
        dbContext.ImportedExecutions.Add(imported);
        await dbContext.SaveChangesAsync();
        var longTrade = CreateTrade(account.Id, TradeDirection.Long);
        var shortTrade = CreateTrade(account.Id, TradeDirection.Short);
        dbContext.Trades.AddRange(longTrade, shortTrade);
        await dbContext.SaveChangesAsync();
        var closing = new TradeExecution(
            longTrade.Id,
            "reversal",
            ExecutionSide.Sell,
            20_000m,
            2m,
            Now,
            2m,
            0.4m,
            ExecutionType.Exit,
            Now,
            imported.Id);
        var opening = new TradeExecution(
            shortTrade.Id,
            "reversal",
            ExecutionSide.Sell,
            20_000m,
            3m,
            Now,
            3m,
            0.6m,
            ExecutionType.Entry,
            Now,
            imported.Id);
        dbContext.TradeExecutions.AddRange(closing, opening);
        await dbContext.SaveChangesAsync();
        imported.MarkGrouped(longTrade.Id, closing.Id, Now);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var persisted = await dbContext.ImportedExecutions
            .Include(execution => execution.GeneratedExecutions)
            .SingleAsync(execution => execution.Id == imported.Id);

        persisted.GeneratedExecutions.Should().HaveCount(2);
        persisted.TradeExecutionId.Should().Be(closing.Id);
    }

    [Fact]
    public async Task RolledBackBatchIsNotPersisted()
    {
        Guid batchId;
        await using (var dbContext = fixture.CreateDbContext())
        {
            var user = CreateUser();
            dbContext.Users.Add(user);
            var account = CreateAccount(user.Id);
            dbContext.TradingAccounts.Add(account);
            await dbContext.SaveChangesAsync();
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            var batch = ImportBatch.Start(
                account.Id,
                ImportSource.TradovateCsv,
                "rollback.csv",
                Hash(),
                Now);
            batchId = batch.Id;
            dbContext.ImportBatches.Add(batch);
            await dbContext.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        await using var verificationContext = fixture.CreateDbContext();
        (await verificationContext.ImportBatches.AnyAsync(batch => batch.Id == batchId)).Should().BeFalse();
    }

    private static async Task<(TradingAccount Account, ImportBatch Batch)> CreateAccountAndBatchAsync(
        TradingCoach.Infrastructure.Persistence.TradingCoachDbContext dbContext,
        string fileHash)
    {
        var user = CreateUser();
        var account = CreateAccount(user.Id);
        var batch = ImportBatch.Start(
            account.Id,
            ImportSource.TradovateCsv,
            $"{Guid.NewGuid():N}.csv",
            fileHash,
            Now);
        dbContext.Users.Add(user);
        dbContext.TradingAccounts.Add(account);
        dbContext.ImportBatches.Add(batch);
        await dbContext.SaveChangesAsync();
        return (account, batch);
    }

    private static ApplicationUser CreateUser() => new()
    {
        UserName = $"persistence-{Guid.NewGuid():N}@example.test",
        Email = $"persistence-{Guid.NewGuid():N}@example.test",
    };

    private static TradingAccount CreateAccount(Guid userId) =>
        new(
            userId,
            $"Persistence {Guid.NewGuid():N}",
            "Tradovate",
            null,
            AccountType.Demo,
            50_000m,
            "USD",
            true,
            Now);

    private static ImportedExecution CreateImported(
        Guid batchId,
        Guid accountId,
        string sourceKey,
        decimal quantity = 1m,
        ExecutionSide side = ExecutionSide.Buy) =>
        new(
            batchId,
            accountId,
            2,
            "NQ",
            "NQU6",
            side,
            20_000m,
            quantity,
            Now,
            1m,
            0.25m,
            $"external-{Guid.NewGuid():N}",
            null,
            sourceKey,
            Hash(),
            "{\"symbol\":\"NQ\"}",
            Now);

    private static Trade CreateTrade(Guid accountId, TradeDirection direction) =>
        new(
            accountId,
            "NQ",
            "NQU6",
            direction,
            Now,
            null,
            null,
            null,
            TradingSession.NewYorkAm,
            MarketBias.Unknown,
            false,
            null,
            null,
            Now);

    private static string Hash() => Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
}
