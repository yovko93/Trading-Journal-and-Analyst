using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class ClassificationWeeklyInputTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DeletedJournalEntryIsExcludedFromWeeklyAggregation()
    {
        var deleted = Entry(TraderEmotion.Revenge, 9, 2, Now);
        deleted.SoftDelete(Now.AddMinutes(1));
        var active = Entry(TraderEmotion.Calm, 7, 8, Now.AddMinutes(-1));

        var selection = WeeklyJournalAggregator.Select([deleted, active]);

        selection.PrimaryEmotion.Should().Be(TraderEmotion.Calm);
        selection.DisciplineScore.Should().Be(8);
    }

    [Fact]
    public void AiRelevantTagsMistakesAndNotesChangeInputHash()
    {
        var hasher = new WeeklyInputHasher();
        var first = Trade(tags: ["Breakout"], mistakes: ["Fomo|High"], notes: "Waited for confirmation");
        var second = first with { Tags = ["Trend"], Notes = "Entered early" };

        hasher.Calculate([first]).Should().NotBe(hasher.Calculate([second]));
    }

    private static TradeJournalEntry Entry(TraderEmotion emotion, int confidence, int discipline, DateTimeOffset at) =>
        new(Guid.NewGuid(), JournalEntryType.PostTrade, emotion, confidence, discipline, "Journal", at);

    private static WeeklyTradeInput Trade(IReadOnlyList<string> tags, IReadOnlyList<string> mistakes, string notes) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "NQ", "NQU6", TradeDirection.Long,
            TradingSession.NewYorkAm, MarketBias.Bullish, "Breakout", true, Now.AddMinutes(-5), Now,
            1m, 1m, 20_000m, 20_010m, 200m, 1m, 0m, 199m, 100m, 1.99m, 5m,
            TraderEmotion.Calm, 8, 9, tags, mistakes, notes);
}
