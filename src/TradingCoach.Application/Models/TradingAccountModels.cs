using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record CreateTradingAccountCommand(
    Guid UserId,
    string Name,
    string Broker,
    string? ExternalAccountId,
    AccountType AccountType,
    decimal StartingBalance,
    string? Currency,
    bool IsActive);

public sealed record TradingAccountModel(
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
