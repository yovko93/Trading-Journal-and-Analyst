using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public interface ITradingAccountService
{
    Task<TradingAccountModel> CreateAsync(
        CreateTradingAccountCommand command,
        CancellationToken cancellationToken);

    Task<TradingAccountModel?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradingAccountModel>> ListAsync(
        Guid? userId,
        CancellationToken cancellationToken);
}
