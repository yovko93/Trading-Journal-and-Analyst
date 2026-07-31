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
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<TradeTag> TradeTags => _tradeTags;
}
