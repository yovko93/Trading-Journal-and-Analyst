using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.TradingAccounts;

public sealed record CreateTradingAccountRequest
{
    public Guid UserId { get; init; }

    [Required]
    [StringLength(120)]
    public required string Name { get; init; }

    [Required]
    [StringLength(120)]
    public required string Broker { get; init; }

    [StringLength(160)]
    public string? ExternalAccountId { get; init; }

    public AccountType AccountType { get; init; }

    public decimal StartingBalance { get; init; }

    [StringLength(3, MinimumLength = 3)]
    public string? Currency { get; init; } = "USD";

    public bool IsActive { get; init; } = true;
}

public sealed record TradingAccountResponse(
    Guid Id,
    Guid UserId,
    string Name,
    string Broker,
    string? ExternalAccountId,
    AccountType AccountType,
    decimal StartingBalance,
    string Currency,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
