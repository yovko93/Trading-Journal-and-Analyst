using Microsoft.Extensions.Logging;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Infrastructure.Notifications;

internal sealed partial class LoggingEmailNotificationProvider(
    ILogger<LoggingEmailNotificationProvider> logger) : IEmailNotificationProvider
{
    public Task<NotificationProviderResult> SendAsync(NotificationDeliveryRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var maskedRecipient = Mask(request.Recipient);
        if (logger.IsEnabled(LogLevel.Information))
            LogDelivery(logger, maskedRecipient, request.Type, request.Subject);
        return Task.FromResult(new NotificationProviderResult($"logging-{request.NotificationId:N}"));
    }

    private static string Mask(string value)
    {
        var at = value.IndexOf('@');
        return at <= 1 ? "***" : $"{value[0]}***{value[(at - 1)..]}";
    }

    [LoggerMessage(EventId = 100, Level = LogLevel.Information, SkipEnabledCheck = true,
        Message = "Development email notification delivered to {MaskedRecipient}; type {NotificationType}; subject {Subject}.")]
    private static partial void LogDelivery(ILogger logger, string maskedRecipient,
        TradingCoach.Domain.Enums.NotificationType notificationType, string subject);
}
