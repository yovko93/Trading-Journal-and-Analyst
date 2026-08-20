using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyReviewFinding
{
    private readonly List<WeeklyReviewTradeReference> _tradeReferences = [];

    private WeeklyReviewFinding()
    {
    }

    public WeeklyReviewFinding(
        Guid weeklyReviewId,
        WeeklyFindingType findingType,
        FindingSeverity severity,
        string title,
        string description,
        string? recommendation,
        DateTimeOffset createdAt,
        Guid? weeklyReviewAiAnalysisId = null)
        : this(
            weeklyReviewId,
            findingType,
            severity,
            FindingSource.Manual,
            title,
            description,
            recommendation,
            createdAt,
            weeklyReviewAiAnalysisId)
    {
    }

    public WeeklyReviewFinding(
        Guid weeklyReviewId,
        WeeklyFindingType findingType,
        FindingSeverity severity,
        FindingSource source,
        string title,
        string description,
        string? recommendation,
        DateTimeOffset createdAt,
        Guid? weeklyReviewAiAnalysisId = null)
    {
        Id = Guid.NewGuid();
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        FindingType = Guard.Defined(findingType, nameof(findingType));
        Severity = Guard.Defined(severity, nameof(severity));
        Source = Guard.Defined(source, nameof(source));
        Title = Guard.Required(title, nameof(title));
        Description = Guard.Required(description, nameof(description));
        Recommendation = Guard.Optional(recommendation);
        CreatedAt = Guard.Utc(createdAt);
        WeeklyReviewAiAnalysisId = weeklyReviewAiAnalysisId;
    }

    public Guid Id { get; private set; }

    public Guid WeeklyReviewId { get; private set; }

    public WeeklyReview? WeeklyReview { get; private set; }

    public WeeklyFindingType FindingType { get; private set; }

    public FindingSeverity Severity { get; private set; }

    public FindingSource Source { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string? Recommendation { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? WeeklyReviewAiAnalysisId { get; private set; }

    public WeeklyReviewAiAnalysis? WeeklyReviewAiAnalysis { get; private set; }

    public IReadOnlyCollection<WeeklyReviewTradeReference> TradeReferences => _tradeReferences;

    public void AddTradeReference(WeeklyReviewTradeReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (reference.WeeklyReviewFindingId != Id)
        {
            throw new InvalidOperationException("Trade reference belongs to another finding.");
        }

        _tradeReferences.Add(reference);
    }
}
