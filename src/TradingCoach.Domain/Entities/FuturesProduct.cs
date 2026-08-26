using TradingCoach.Domain.Common;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class FuturesProduct
{
    private FuturesProduct() { }

    public FuturesProduct(string rootSymbol, string name, string exchange, string currency,
        decimal tickSize, decimal tickValue, decimal pointValue, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        RootSymbol = NormalizeRoot(rootSymbol);
        Name = Guard.Required(name, nameof(name));
        Exchange = Guard.Required(exchange, nameof(exchange));
        Currency = Guard.Required(currency, nameof(currency)).ToUpperInvariant();
        TickSize = Guard.Positive(tickSize, nameof(tickSize));
        TickValue = Guard.Positive(tickValue, nameof(tickValue));
        PointValue = Guard.Positive(pointValue, nameof(pointValue));
        IsActive = true;
        CreatedAt = UpdatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Exchange { get; private set; } = string.Empty;
    public string Currency { get; private set; } = string.Empty;
    public decimal TickSize { get; private set; }
    public decimal TickValue { get; private set; }
    public decimal PointValue { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ICollection<FuturesContract> Contracts { get; private set; } = [];

    public void Update(string name, string exchange, string currency, decimal tickSize,
        decimal tickValue, decimal pointValue, bool isActive, DateTimeOffset now)
    {
        Name = Guard.Required(name, nameof(name));
        Exchange = Guard.Required(exchange, nameof(exchange));
        Currency = Guard.Required(currency, nameof(currency)).ToUpperInvariant();
        TickSize = Guard.Positive(tickSize, nameof(tickSize));
        TickValue = Guard.Positive(tickValue, nameof(tickValue));
        PointValue = Guard.Positive(pointValue, nameof(pointValue));
        IsActive = isActive;
        UpdatedAt = Guard.Utc(now);
    }

    private static string NormalizeRoot(string value)
    {
        var root = Guard.Required(value, nameof(value)).ToUpperInvariant();
        if (root.Length > 12 || root.Any(character => !char.IsLetterOrDigit(character)))
            throw new DomainValidationException("RootSymbol must contain at most 12 letters or digits.");
        return root;
    }
}

public sealed record CanonicalFuturesProductSpecification(
    Guid Id, string RootSymbol, string Name, string Exchange, string Currency,
    decimal TickSize, decimal TickValue, decimal PointValue);

public static class CanonicalFuturesProductCatalog
{
    public static readonly DateTimeOffset SeededAt = new(2026, 8, 20, 0, 0, 0, TimeSpan.Zero);

    public static readonly IReadOnlyList<CanonicalFuturesProductSpecification> Products =
    [
        new(Guid.Parse("7f4f26e9-7041-4b74-8ea3-5e55a72b9a01"), "NQ", "E-mini Nasdaq-100 Futures", "CME", "USD", 0.25m, 5m, 20m),
        new(Guid.Parse("7f4f26e9-7041-4b74-8ea3-5e55a72b9a02"), "ES", "E-mini S&P 500 Futures", "CME", "USD", 0.25m, 12.50m, 50m),
        new(Guid.Parse("7f4f26e9-7041-4b74-8ea3-5e55a72b9a03"), "YM", "E-mini Dow Futures", "CBOT/CME Group", "USD", 1m, 5m, 5m),
    ];

    public static CanonicalFuturesProductSpecification? Find(string rootSymbol) =>
        Products.FirstOrDefault(value => value.RootSymbol.Equals(rootSymbol?.Trim(), StringComparison.OrdinalIgnoreCase));
}
