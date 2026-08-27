using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Exceptions;

public enum IctMarketAiRequestErrorKind { Validation, NotFound, Conflict, ServiceUnavailable }

public sealed class IctMarketAiRequestException(string errorCode, string message,
    IctMarketAiRequestErrorKind kind = IctMarketAiRequestErrorKind.Validation) : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
    public IctMarketAiRequestErrorKind Kind { get; } = kind;
}

public sealed class IctMarketAiProviderException(AiProviderFailureCategory category,
    string errorCode, string safeMessage, bool isTransient, string? providerRequestId = null,
    Exception? innerException = null) : Exception(safeMessage, innerException)
{
    public AiProviderFailureCategory Category { get; } = category;
    public string ErrorCode { get; } = errorCode;
    public bool IsTransient { get; } = isTransient;
    public string? ProviderRequestId { get; } = providerRequestId;
}
