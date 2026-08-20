using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Exceptions;

public enum WeeklyReviewAiRequestErrorKind
{
    Validation,
    Conflict,
    ServiceUnavailable,
}

public sealed class WeeklyReviewAiRequestException(
    string errorCode,
    string message,
    WeeklyReviewAiRequestErrorKind kind = WeeklyReviewAiRequestErrorKind.Validation)
    : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
    public WeeklyReviewAiRequestErrorKind Kind { get; } = kind;
}

public sealed class WeeklyReviewAiProviderException(
    AiProviderFailureCategory category,
    string errorCode,
    string safeMessage,
    bool isTransient,
    string? providerRequestId = null,
    Exception? innerException = null)
    : Exception(safeMessage, innerException)
{
    public AiProviderFailureCategory Category { get; } = category;
    public string ErrorCode { get; } = errorCode;
    public bool IsTransient { get; } = isTransient;
    public string? ProviderRequestId { get; } = providerRequestId;
}
