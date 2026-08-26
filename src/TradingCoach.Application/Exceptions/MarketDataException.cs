namespace TradingCoach.Application.Exceptions;

public enum MarketDataErrorKind
{
    Validation,
    NotFound,
    Conflict,
    ServiceUnavailable,
    Authentication,
    TransientProvider,
    PermanentProvider,
}

public sealed class MarketDataException(
    string errorCode, string message, MarketDataErrorKind kind,
    TimeSpan? retryAfter = null, Exception? innerException = null) : Exception(message, innerException)
{
    public string ErrorCode { get; } = errorCode;
    public MarketDataErrorKind Kind { get; } = kind;
    public TimeSpan? RetryAfter { get; } = retryAfter;
    public bool IsTransient => Kind == MarketDataErrorKind.TransientProvider;
}
