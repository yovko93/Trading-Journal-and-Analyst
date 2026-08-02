using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class TradingAccount
{
    private readonly List<ImportBatch> _importBatches = [];
    private readonly List<ImportedExecution> _importedExecutions = [];
    private readonly List<Trade> _trades = [];
    private readonly List<WeeklyReview> _weeklyReviews = [];

    private TradingAccount()
    {
    }

    public TradingAccount(
        Guid userId,
        string name,
        string broker,
        string? externalAccountId,
        AccountType accountType,
        decimal startingBalance,
        string? currency,
        bool isActive,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        Name = Guard.Required(name, nameof(name));
        Broker = Guard.Required(broker, nameof(broker));
        ExternalAccountId = Guard.Optional(externalAccountId);
        AccountType = Guard.Defined(accountType, nameof(accountType));
        StartingBalance = startingBalance;
        Currency = string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();
        IsActive = isActive;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Broker { get; private set; } = string.Empty;

    public string? ExternalAccountId { get; private set; }

    public AccountType AccountType { get; private set; }

    public decimal StartingBalance { get; private set; }

    public string Currency { get; private set; } = "USD";

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<Trade> Trades => _trades;

    public IReadOnlyCollection<ImportBatch> ImportBatches => _importBatches;

    public IReadOnlyCollection<ImportedExecution> ImportedExecutions => _importedExecutions;

    public IReadOnlyCollection<WeeklyReview> WeeklyReviews => _weeklyReviews;
}
