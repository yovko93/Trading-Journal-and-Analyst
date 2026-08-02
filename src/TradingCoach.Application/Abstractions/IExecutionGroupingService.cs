using TradingCoach.Application.Models;

namespace TradingCoach.Application.Abstractions;

public interface IExecutionGroupingService
{
    Task<ExecutionGroupingResult> GroupAsync(
        Guid importBatchId,
        CancellationToken cancellationToken);
}

public sealed record ExecutionGroupingResult(
    int CreatedTrades,
    int CreatedExecutions,
    int SkippedRows,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<ImportErrorModel> Errors);
