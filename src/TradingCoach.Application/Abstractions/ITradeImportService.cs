using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface ITradeImportService
{
    Task<TradeImportResult> ImportAsync(
        TradeImportCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportBatchModel>> ListAsync(
        Guid tradingAccountId,
        CancellationToken cancellationToken);

    Task<ImportBatchModel?> GetAsync(
        Guid tradingAccountId,
        Guid importBatchId,
        CancellationToken cancellationToken);

    Task<PagedResult<ImportRowModel>?> ListRowsAsync(
        Guid tradingAccountId,
        Guid importBatchId,
        int page,
        int pageSize,
        ImportedExecutionStatus? status,
        CancellationToken cancellationToken);
}
