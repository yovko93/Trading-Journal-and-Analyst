using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using TradingCoach.Application.Abstractions;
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
        _apiFactory ??= CreateApiFactory();
        return _apiFactory.CreateClient();
    }

    public WebApplicationFactory<Program> CreateApiFactory(
        bool aiEnabled = false,
        IWeeklyReviewAiProvider? aiProvider = null,
        bool marketAiEnabled = false,
        bool marketDataAiUseApproved = false,
        IIctMarketAnalysisAiProvider? marketAiProvider = null,
        IClock? clock = null,
        bool marketDataEnabled = false,
        bool syntheticMarketDataEnabled = false,
        IHistoricalMarketDataProvider? marketDataProvider = null) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:TradingCoach", _container.GetConnectionString());
                builder.UseSetting("OpenAI:Enabled", aiEnabled.ToString());
                builder.UseSetting("OpenAI:WeeklyReview:Model", "test-model");
                builder.UseSetting("OpenAI:WeeklyReview:PollIntervalSeconds", "1");
                builder.UseSetting("OpenAI:WeeklyReview:LeaseDurationSeconds", "30");
                builder.UseSetting("OpenAI:WeeklyReview:MaxJobAttempts", "3");
                builder.UseSetting("MarketAnalysis:Ai:Enabled", marketAiEnabled.ToString());
                builder.UseSetting("MarketAnalysis:Ai:MarketDataAiUseApproved", marketDataAiUseApproved.ToString());
                builder.UseSetting("OpenAI:MarketAnalysis:Model", "test-model");
                builder.UseSetting("OpenAI:MarketAnalysis:PollIntervalSeconds", "1");
                builder.UseSetting("OpenAI:MarketAnalysis:LeaseDurationSeconds", "30");
                builder.UseSetting("OpenAI:MarketAnalysis:MaxJobAttempts", "3");
                builder.UseSetting("OpenAI:PricingVersion", "test-pricing-v1");
                builder.UseSetting("OpenAI:Pricing:test-model:InputPerMillionUsd", "2.0");
                builder.UseSetting("OpenAI:Pricing:test-model:CachedInputPerMillionUsd", "0.5");
                builder.UseSetting("OpenAI:Pricing:test-model:OutputPerMillionUsd", "10.0");
                builder.UseSetting("AiPricing:CatalogVersion", "test-pricing-v1");
                builder.UseSetting("AiPricing:Models:test-model:InputPerMillionUsd", "2.0");
                builder.UseSetting("AiPricing:Models:test-model:CachedInputPerMillionUsd", "0.5");
                builder.UseSetting("AiPricing:Models:test-model:OutputPerMillionUsd", "10.0");
                builder.UseSetting("MarketData:Enabled", marketDataEnabled.ToString());
                builder.UseSetting("MarketData:SyntheticFixtureEnabled", syntheticMarketDataEnabled.ToString());
                builder.UseSetting("MarketData:Databento:Enabled", marketDataEnabled.ToString());
                builder.ConfigureServices(services =>
                {
                    if (aiProvider is not null)
                    {
                        services.RemoveAll<IWeeklyReviewAiProvider>();
                        services.AddSingleton(aiProvider);
                    }
                    if (marketAiProvider is not null)
                    {
                        services.RemoveAll<IIctMarketAnalysisAiProvider>();
                        services.AddSingleton(marketAiProvider);
                    }
                    if (clock is not null)
                    {
                        services.RemoveAll<IClock>();
                        services.AddSingleton(clock);
                    }
                    if (marketDataProvider is not null)
                    {
                        services.RemoveAll<IHistoricalMarketDataProvider>();
                        services.AddSingleton(marketDataProvider);
                    }
                });
            });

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
