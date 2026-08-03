using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyJournalAggregatorTests
{
    [Fact]
    public void SelectsLatestPostTradeEmotionAndLatestPreAndPostScores()
    {
        var tradeId = Guid.NewGuid();
        var entries = new[]
        {
            Entry(tradeId, JournalEntryType.PreTrade, TraderEmotion.Confident, 6, null, 0),
            Entry(tradeId, JournalEntryType.PreTrade, TraderEmotion.Calm, 8, null, 1),
            Entry(tradeId, JournalEntryType.PostTrade, TraderEmotion.Fearful, null, 4, 2),
            Entry(tradeId, JournalEntryType.PostTrade, TraderEmotion.Fomo, null, 7, 3),
        };

        var result = WeeklyJournalAggregator.Select(entries);

        result.PrimaryEmotion.Should().Be(TraderEmotion.Fomo);
        result.ConfidenceScore.Should().Be(8);
        result.DisciplineScore.Should().Be(7);
    }

    [Fact]
    public void FallsBackToLatestNonNeutralEmotionAndThenNeutral()
    {
        var tradeId = Guid.NewGuid();
        WeeklyJournalAggregator.Select(
                [Entry(tradeId, JournalEntryType.DuringTrade, TraderEmotion.Anxious, null, null, 0)])
            .PrimaryEmotion.Should().Be(TraderEmotion.Anxious);
        WeeklyJournalAggregator.Select([]).PrimaryEmotion.Should().Be(TraderEmotion.Neutral);
    }

    private static TradeJournalEntry Entry(
        Guid tradeId,
        JournalEntryType type,
        TraderEmotion emotion,
        int? confidence,
        int? discipline,
        int minute) =>
        new(tradeId, type, emotion, confidence, discipline, "Journal", WeeklyTestData.Start.AddMinutes(minute));
}
