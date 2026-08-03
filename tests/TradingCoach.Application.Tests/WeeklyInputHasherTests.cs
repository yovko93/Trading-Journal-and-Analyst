using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyInputHasherTests
{
    private readonly WeeklyInputHasher _hasher = new();

    [Fact]
    public void SameInputsProduceSameHashRegardlessOfOrder()
    {
        var trades = new[] { WeeklyTestData.Trade(10m, 0), WeeklyTestData.Trade(-5m, 1) };

        _hasher.Calculate(trades).Should().Be(_hasher.Calculate(trades.Reverse().ToArray()));
    }

    [Fact]
    public void RelevantTradeChangeChangesHash()
    {
        var trade = WeeklyTestData.Trade(10m);

        _hasher.Calculate([trade]).Should().NotBe(_hasher.Calculate([trade with { NetProfitLoss = 11m }]));
    }

    [Fact]
    public void JournalMetricChangeChangesHash()
    {
        var trade = WeeklyTestData.Trade(10m);

        _hasher.Calculate([trade]).Should().NotBe(
            _hasher.Calculate([trade with { PrimaryEmotion = TraderEmotion.Fomo }]));
    }
}
