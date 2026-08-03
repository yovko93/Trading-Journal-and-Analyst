using TradingCoach.Domain.Common;

namespace TradingCoach.Domain.Entities;

public sealed class TradingSetup
{
    private readonly List<Trade> _trades = [];

    private TradingSetup() { }

    public TradingSetup(Guid userId, string name, string? description, string? entryModel,
        string? confirmationRules, string? invalidationRules, string? targetingRules, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        Apply(name, description, entryModel, confirmationRules, invalidationRules, targetingRules);
        IsActive = true;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? EntryModel { get; private set; }
    public string? ConfirmationRules { get; private set; }
    public string? InvalidationRules { get; private set; }
    public string? TargetingRules { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<Trade> Trades => _trades;

    public void Update(string name, string? description, string? entryModel, string? confirmationRules,
        string? invalidationRules, string? targetingRules, DateTimeOffset updatedAt)
    {
        Apply(name, description, entryModel, confirmationRules, invalidationRules, targetingRules);
        UpdatedAt = Guard.Utc(updatedAt);
    }

    public void Archive(DateTimeOffset updatedAt) { IsActive = false; IsArchived = true; UpdatedAt = Guard.Utc(updatedAt); }
    public void Reactivate(DateTimeOffset updatedAt) { IsActive = true; IsArchived = false; UpdatedAt = Guard.Utc(updatedAt); }

    private void Apply(string name, string? description, string? entryModel, string? confirmationRules,
        string? invalidationRules, string? targetingRules)
    {
        Name = Guard.Required(name, nameof(name));
        NormalizedName = Name.ToUpperInvariant();
        Description = Guard.Optional(description);
        EntryModel = Guard.Optional(entryModel);
        ConfirmationRules = Guard.Optional(confirmationRules);
        InvalidationRules = Guard.Optional(invalidationRules);
        TargetingRules = Guard.Optional(targetingRules);
    }
}
