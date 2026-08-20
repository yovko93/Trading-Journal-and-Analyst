using TradingCoach.Application.Abstractions;

namespace TradingCoach.Worker;

internal sealed class WorkerCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;
    public Guid UserId => throw new InvalidOperationException(
        "The Worker has no ambient user. Scheduled operations must use their persisted trusted UserId.");
    public string? Email => null;
}
