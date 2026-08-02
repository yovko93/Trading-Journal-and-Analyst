using TradingCoach.Domain.Common;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class ImportRowError
{
    private ImportRowError()
    {
    }

    public ImportRowError(
        Guid importBatchId,
        int sourceRowNumber,
        string errorCode,
        string errorMessage,
        string rawDataJson,
        DateTimeOffset createdAt)
    {
        if (sourceRowNumber < 1)
        {
            throw new DomainValidationException("SourceRowNumber must be greater than zero.");
        }

        Id = Guid.NewGuid();
        ImportBatchId = Guard.NotEmpty(importBatchId, nameof(importBatchId));
        SourceRowNumber = sourceRowNumber;
        ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        ErrorMessage = Guard.Required(errorMessage, nameof(errorMessage));
        RawDataJson = Guard.Required(rawDataJson, nameof(rawDataJson));
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid ImportBatchId { get; private set; }
    public ImportBatch? ImportBatch { get; private set; }
    public int SourceRowNumber { get; private set; }
    public string ErrorCode { get; private set; } = string.Empty;
    public string ErrorMessage { get; private set; } = string.Empty;
    public string RawDataJson { get; private set; } = "{}";
    public DateTimeOffset CreatedAt { get; private set; }
}
