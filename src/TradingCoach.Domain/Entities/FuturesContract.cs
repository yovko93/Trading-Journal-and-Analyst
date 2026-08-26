using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class FuturesContract
{
    private FuturesContract() { }

    public FuturesContract(Guid futuresProductId, string symbol, string provider, string providerSymbol,
        string expirationMonthCode, int expirationYear, DateTimeOffset? firstTradeAt,
        DateTimeOffset? lastTradeAt, DateTimeOffset expirationAt, long? providerInstrumentId,
        bool isOutright, bool isActive, DateTimeOffset definitionEffectiveFrom, DateTimeOffset now)
    {
        if (expirationYear is < 1900 or > 2200) throw new DomainValidationException("ExpirationYear is invalid.");
        var month = Guard.Required(expirationMonthCode, nameof(expirationMonthCode)).ToUpperInvariant();
        if (month.Length != 1 || !"FGHJKMNQUVXZ".Contains(month, StringComparison.Ordinal))
            throw new DomainValidationException("ExpirationMonthCode is invalid.");
        Id = Guid.NewGuid(); FuturesProductId = Guard.NotEmpty(futuresProductId, nameof(futuresProductId));
        Symbol = Guard.Required(symbol, nameof(symbol)).ToUpperInvariant();
        Provider = Guard.Required(provider, nameof(provider));
        ProviderSymbol = Guard.Required(providerSymbol, nameof(providerSymbol)).ToUpperInvariant();
        ExpirationMonthCode = month; ExpirationYear = expirationYear;
        FirstTradeAt = firstTradeAt?.ToUniversalTime(); LastTradeAt = lastTradeAt?.ToUniversalTime();
        ExpirationAt = Guard.Utc(expirationAt); ProviderInstrumentId = providerInstrumentId;
        IsOutright = isOutright; IsActive = isActive;
        DefinitionEffectiveFrom = Guard.Utc(definitionEffectiveFrom);
        CreatedAt = UpdatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public Guid FuturesProductId { get; private set; }
    public FuturesProduct? FuturesProduct { get; private set; }
    public string Symbol { get; private set; } = string.Empty;
    public string Provider { get; private set; } = string.Empty;
    public string ProviderSymbol { get; private set; } = string.Empty;
    public string ExpirationMonthCode { get; private set; } = string.Empty;
    public int ExpirationYear { get; private set; }
    public DateTimeOffset? FirstTradeAt { get; private set; }
    public DateTimeOffset? LastTradeAt { get; private set; }
    public DateTimeOffset ExpirationAt { get; private set; }
    public long? ProviderInstrumentId { get; private set; }
    public bool IsOutright { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset DefinitionEffectiveFrom { get; private set; }
    public DateTimeOffset? DefinitionEffectiveTo { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ICollection<FuturesContractProviderIdentity> ProviderIdentities { get; private set; } = [];

    public void UpdateDefinition(string providerSymbol, long? providerInstrumentId,
        DateTimeOffset? firstTradeAt, DateTimeOffset? lastTradeAt, DateTimeOffset expirationAt,
        bool isActive, DateTimeOffset effectiveFrom, DateTimeOffset now)
    {
        ProviderSymbol = Guard.Required(providerSymbol, nameof(providerSymbol)).ToUpperInvariant();
        ProviderInstrumentId = providerInstrumentId;
        FirstTradeAt = firstTradeAt?.ToUniversalTime(); LastTradeAt = lastTradeAt?.ToUniversalTime();
        ExpirationAt = Guard.Utc(expirationAt); IsActive = isActive;
        DefinitionEffectiveFrom = Guard.Utc(effectiveFrom); DefinitionEffectiveTo = null;
        UpdatedAt = Guard.Utc(now);
    }

    public void Deactivate(DateTimeOffset effectiveTo, DateTimeOffset now)
    {
        IsActive = false; DefinitionEffectiveTo = Guard.Utc(effectiveTo); UpdatedAt = Guard.Utc(now);
    }
}

public sealed class FuturesContractProviderIdentity
{
    private FuturesContractProviderIdentity() { }
    public FuturesContractProviderIdentity(Guid futuresContractId, string provider, string providerSymbol,
        long? providerInstrumentId, DateTimeOffset effectiveFrom, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); FuturesContractId = Guard.NotEmpty(futuresContractId, nameof(futuresContractId));
        Provider = Guard.Required(provider, nameof(provider));
        ProviderSymbol = Guard.Required(providerSymbol, nameof(providerSymbol)).ToUpperInvariant();
        ProviderInstrumentId = providerInstrumentId; EffectiveFrom = Guard.Utc(effectiveFrom);
        CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid FuturesContractId { get; private set; }
    public FuturesContract? FuturesContract { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ProviderSymbol { get; private set; } = string.Empty;
    public long? ProviderInstrumentId { get; private set; }
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public void Close(DateTimeOffset effectiveTo) => EffectiveTo = Guard.Utc(effectiveTo);
}

public sealed class FuturesContractRoll
{
    private FuturesContractRoll() { }
    public FuturesContractRoll(Guid futuresProductId, Guid fromContractId, Guid toContractId,
        FuturesRollRule rollRule, DateTimeOffset effectiveAt, string source, string? reason, DateTimeOffset now)
    {
        if (fromContractId == toContractId) throw new DomainValidationException("A roll must change the contract.");
        Id = Guid.NewGuid(); FuturesProductId = Guard.NotEmpty(futuresProductId, nameof(futuresProductId));
        FromContractId = Guard.NotEmpty(fromContractId, nameof(fromContractId));
        ToContractId = Guard.NotEmpty(toContractId, nameof(toContractId));
        RollRule = Guard.Defined(rollRule, nameof(rollRule)); EffectiveAt = Guard.Utc(effectiveAt);
        Source = Guard.Required(source, nameof(source)); Reason = Guard.Optional(reason); CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid FuturesProductId { get; private set; }
    public FuturesProduct? FuturesProduct { get; private set; }
    public Guid FromContractId { get; private set; }
    public FuturesContract? FromContract { get; private set; }
    public Guid ToContractId { get; private set; }
    public FuturesContract? ToContract { get; private set; }
    public FuturesRollRule RollRule { get; private set; }
    public DateTimeOffset EffectiveAt { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
