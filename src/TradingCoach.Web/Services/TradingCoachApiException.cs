namespace TradingCoach.Web.Services;

public sealed class TradingCoachApiException(
    int statusCode,
    string message,
    Guid? existingImportBatchId = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public Guid? ExistingImportBatchId { get; } = existingImportBatchId;
}
