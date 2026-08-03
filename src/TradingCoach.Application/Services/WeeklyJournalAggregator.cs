using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public static class WeeklyJournalAggregator
{
    public static WeeklyJournalSelection Select(IReadOnlyCollection<TradeJournalEntry> entries)
    {
        var ordered = entries.Where(entry => !entry.IsDeleted)
            .OrderByDescending(entry => entry.CreatedAt).ThenByDescending(entry => entry.Id).ToArray();
        var emotion = ordered.FirstOrDefault(entry =>
                entry.EntryType == JournalEntryType.PostTrade && entry.Emotion != TraderEmotion.Neutral)?.Emotion
            ?? ordered.FirstOrDefault(entry => entry.Emotion != TraderEmotion.Neutral)?.Emotion;
        var confidence = ordered.FirstOrDefault(entry =>
            entry.EntryType == JournalEntryType.PreTrade && entry.ConfidenceScore is not null)?.ConfidenceScore;
        var discipline = ordered.FirstOrDefault(entry =>
            entry.EntryType == JournalEntryType.PostTrade && entry.DisciplineScore is not null)?.DisciplineScore;
        return new(emotion ?? TraderEmotion.Neutral, confidence, discipline);
    }
}

public sealed record WeeklyJournalSelection(
    TraderEmotion? PrimaryEmotion,
    int? ConfidenceScore,
    int? DisciplineScore);
