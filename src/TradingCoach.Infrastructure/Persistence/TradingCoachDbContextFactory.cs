using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TradingCoach.Infrastructure.Persistence;

public sealed class TradingCoachDbContextFactory : IDesignTimeDbContextFactory<TradingCoachDbContext>
{
    public TradingCoachDbContext CreateDbContext(string[] args)
    {
        const string defaultConnection =
            "Host=localhost;Port=5432;Database=tradingcoach_dev;Username=tradingcoach;Password=tradingcoach_dev";
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__TradingCoach")
            ?? defaultConnection;

        var options = new DbContextOptionsBuilder<TradingCoachDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new TradingCoachDbContext(options);
    }
}
