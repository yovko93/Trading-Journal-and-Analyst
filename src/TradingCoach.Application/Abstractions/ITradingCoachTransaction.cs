namespace TradingCoach.Application.Abstractions;

public interface ITradingCoachTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);

    Task RollbackAsync(CancellationToken cancellationToken);
}
