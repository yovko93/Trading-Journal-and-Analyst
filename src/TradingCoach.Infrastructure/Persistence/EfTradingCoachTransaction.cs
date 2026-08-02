using Microsoft.EntityFrameworkCore.Storage;
using TradingCoach.Application.Abstractions;

namespace TradingCoach.Infrastructure.Persistence;

internal sealed class EfTradingCoachTransaction(IDbContextTransaction transaction)
    : ITradingCoachTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken) =>
        transaction.CommitAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken) =>
        transaction.RollbackAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
