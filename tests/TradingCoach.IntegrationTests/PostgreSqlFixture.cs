using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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
    private WebApplicationFactory<Program>? _apiFactory;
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

    public HttpClient CreateApiClient()
    {
        _apiFactory ??= new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:TradingCoach", _container.GetConnectionString());
            });
        return _apiFactory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        _apiFactory?.Dispose();
        await _container.DisposeAsync();
    }
}
