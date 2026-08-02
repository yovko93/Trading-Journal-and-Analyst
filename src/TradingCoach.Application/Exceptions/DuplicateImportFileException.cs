namespace TradingCoach.Application.Exceptions;

public sealed class DuplicateImportFileException(Guid existingImportBatchId) : Exception(
    "This file has already been imported for the selected trading account.")
{
    public Guid ExistingImportBatchId { get; } = existingImportBatchId;
}
