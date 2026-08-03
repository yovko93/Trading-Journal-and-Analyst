using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class TradeJournalEntry
{
    private TradeJournalEntry()
    {
    }

    public TradeJournalEntry(
        Guid tradeId,
        JournalEntryType entryType,
        TraderEmotion emotion,
        int? confidenceScore,
        int? disciplineScore,
        string content,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        EntryType = Guard.Defined(entryType, nameof(entryType));
        Emotion = Guard.Defined(emotion, nameof(emotion));
        ConfidenceScore = Guard.Score(confidenceScore, 1, 10, nameof(confidenceScore));
        DisciplineScore = Guard.Score(disciplineScore, 1, 10, nameof(disciplineScore));
        Content = Guard.Required(content, nameof(content));
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }

    public Guid TradeId { get; private set; }

    public Trade? Trade { get; private set; }

    public JournalEntryType EntryType { get; private set; }

    public TraderEmotion Emotion { get; private set; }

    public int? ConfidenceScore { get; private set; }

    public int? DisciplineScore { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public void Update(
        JournalEntryType entryType,
        TraderEmotion emotion,
        int? confidenceScore,
        int? disciplineScore,
        string content,
        DateTimeOffset updatedAt)
    {
        if (IsDeleted)
        {
            throw new Domain.Exceptions.DomainValidationException("Deleted journal entries cannot be edited.");
        }

        EntryType = Guard.Defined(entryType, nameof(entryType));
        Emotion = Guard.Defined(emotion, nameof(emotion));
        ConfidenceScore = Guard.Score(confidenceScore, 1, 10, nameof(confidenceScore));
        DisciplineScore = Guard.Score(disciplineScore, 1, 10, nameof(disciplineScore));
        Content = Guard.Required(content, nameof(content));
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void SoftDelete(DateTimeOffset deletedAt)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedAt = Guard.Utc(deletedAt);
        UpdatedAt = DeletedAt.Value;
    }
}
