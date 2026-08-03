using TradingCoach.Domain.Common;

namespace TradingCoach.Domain.Entities;

public sealed class Tag
{
    private readonly List<TradeTag> _tradeTags = [];

    private Tag()
    {
    }

    public Tag(Guid userId, string name, string? description, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        Name = Guard.Required(name, nameof(name));
        NormalizedName = Name.ToUpperInvariant();
        Description = Guard.Optional(description);
        IsActive = true;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<TradeTag> TradeTags => _tradeTags;

    public void Update(string name, string? description, DateTimeOffset updatedAt)
    {
        Name = Guard.Required(name, nameof(name));
        NormalizedName = Name.ToUpperInvariant();
        Description = Guard.Optional(description);
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void Archive(DateTimeOffset updatedAt)
    {
        IsActive = false;
        IsArchived = true;
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void Reactivate(DateTimeOffset updatedAt)
    {
        IsActive = true;
        IsArchived = false;
        UpdatedAt = Guard.Utc(updatedAt);
    }
}
