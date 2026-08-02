using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Application.Services;

public sealed class TradingAccountService(
    ITradingCoachDbContext dbContext,
    IClock clock,
    ICurrentUser currentUser) : ITradingAccountService
{
    public async Task<TradingAccountModel> CreateAsync(
        CreateTradingAccountCommand command,
        CancellationToken cancellationToken)
    {
        var account = new TradingAccount(
            GetRequiredUserId(),
            command.Name,
            command.Broker,
            command.ExternalAccountId,
            command.AccountType,
            command.StartingBalance,
            command.Currency,
            command.IsActive,
            clock.UtcNow);

        dbContext.AddTradingAccount(account);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(account);
    }

    public async Task<TradingAccountModel?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await dbContext.FindTradingAccountAsync(id, GetRequiredUserId(), cancellationToken);
        return account is null ? null : Map(account);
    }

    public async Task<IReadOnlyList<TradingAccountModel>> ListAsync(
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var accounts = await dbContext.ListTradingAccountsAsync(GetRequiredUserId(), cancellationToken);
        return accounts.Select(Map).ToArray();
    }

    private Guid GetRequiredUserId() => currentUser.IsAuthenticated
        ? currentUser.UserId
        : throw new UnauthenticatedUserException();

    private static TradingAccountModel Map(TradingAccount account) =>
        new(
            account.Id,
            account.UserId,
            account.Name,
            account.Broker,
            account.ExternalAccountId,
            account.AccountType,
            account.StartingBalance,
            account.Currency,
            account.IsActive,
            account.CreatedAt,
            account.UpdatedAt);
}
