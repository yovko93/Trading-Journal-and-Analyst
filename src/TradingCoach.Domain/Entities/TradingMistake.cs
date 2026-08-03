using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class TradingMistake
{
    private readonly List<TradeMistake> _tradeMistakes = [];
    private TradingMistake() { }

    public TradingMistake(Guid userId, string name, string? description, MistakeCategory category,
        MistakeSeverity defaultSeverity, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        Apply(name, description, category, defaultSeverity);
        IsActive = true;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public MistakeCategory Category { get; private set; }
    public MistakeSeverity DefaultSeverity { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<TradeMistake> TradeMistakes => _tradeMistakes;

    public void Update(string name, string? description, MistakeCategory category,
        MistakeSeverity defaultSeverity, DateTimeOffset updatedAt)
    {
        Apply(name, description, category, defaultSeverity);
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void Archive(DateTimeOffset updatedAt) { IsActive = false; IsArchived = true; UpdatedAt = Guard.Utc(updatedAt); }
    public void Reactivate(DateTimeOffset updatedAt) { IsActive = true; IsArchived = false; UpdatedAt = Guard.Utc(updatedAt); }

    private void Apply(string name, string? description, MistakeCategory category, MistakeSeverity defaultSeverity)
    {
        Name = Guard.Required(name, nameof(name));
        NormalizedName = Name.ToUpperInvariant();
        Description = Guard.Optional(description);
        Category = Guard.Defined(category, nameof(category));
        DefaultSeverity = Guard.Defined(defaultSeverity, nameof(defaultSeverity));
    }
}
