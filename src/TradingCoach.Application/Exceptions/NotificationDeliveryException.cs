using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Exceptions;

public sealed class NotificationDeliveryException(
    NotificationFailureCategory category,
    string errorCode,
    string safeReason,
    bool isTransient,
    Exception? innerException = null) : Exception(safeReason, innerException)
{
    public NotificationFailureCategory Category { get; } = category;
    public string ErrorCode { get; } = errorCode;
    public bool IsTransient { get; } = isTransient;
}
