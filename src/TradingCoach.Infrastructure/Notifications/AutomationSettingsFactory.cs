using Microsoft.Extensions.Configuration;
using TradingCoach.Application.Models;

namespace TradingCoach.Infrastructure.Notifications;

internal static class AutomationSettingsFactory
{
    public static AutomationRuntimeSettings Create(IConfiguration configuration)
    {
        var scheduler = configuration.GetSection("Automation:Scheduler");
        var email = configuration.GetSection("Notifications:Email");
        return new(
            scheduler.GetValue("Enabled", true),
            TimeSpan.FromSeconds(Math.Clamp(scheduler.GetValue("PollIntervalSeconds", 60), 5, 3600)),
            TimeSpan.FromSeconds(Math.Clamp(scheduler.GetValue("JobPollIntervalSeconds", 5), 1, 300)),
            TimeSpan.FromSeconds(Math.Clamp(scheduler.GetValue("LeaseDurationSeconds", 120), 30, 1800)),
            Math.Clamp(scheduler.GetValue("CatchUpDays", 7), 1, 31),
            Math.Clamp(scheduler.GetValue("MaxJobAttempts", 3), 1, 10),
            Math.Clamp(email.GetValue("MaxAttempts", 3), 1, 10),
            email.GetValue("Enabled", false),
            email["Provider"] ?? "Logging",
            email["FromAddress"] ?? string.Empty,
            email["FromName"] ?? "TradingCoach");
    }
}
