using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TradingCoach.Infrastructure.Persistence;

namespace TradingCoach.IntegrationTests;

[CollectionDefinition(Name)]
public sealed class PostgreSqlTestGroup : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL integration";
}

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("tradingcoach_tests")
        .WithUsername("tradingcoach_tests")
        .WithPassword("integration_test_password")
        .Build();

    public TradingCoachDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<TradingCoachDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;

        return new TradingCoachDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
