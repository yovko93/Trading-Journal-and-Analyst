using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public sealed class WeeklyScheduleCalculator : IWeeklyScheduleCalculator
{
    public WeeklyScheduleOccurrence GetNextOccurrence(
        WeeklyReviewAutomationSettings settings, DateTimeOffset from)
    {
        var zone = ResolveZone(settings.TimeZoneId);
        var localFrom = TimeZoneInfo.ConvertTime(from, zone);
        var localDate = DateOnly.FromDateTime(localFrom.DateTime);
        var delta = ((int)settings.RunDay - (int)localDate.DayOfWeek + 7) % 7;
        var candidateDate = localDate.AddDays(delta);
        var occurrence = Resolve(candidateDate, settings.RunTimeLocal, zone);
        if (occurrence.ScheduledForUtc <= from.ToUniversalTime())
            occurrence = Resolve(candidateDate.AddDays(7), settings.RunTimeLocal, zone);
        return occurrence;
    }

    public WeeklyScheduleOccurrence GetMostRecentOccurrence(
        WeeklyReviewAutomationSettings settings, DateTimeOffset atOrBefore)
    {
        var next = GetNextOccurrence(settings, atOrBefore.AddDays(-8));
        while (true)
        {
            var candidate = GetNextOccurrence(settings, next.ScheduledForUtc);
            if (candidate.ScheduledForUtc > atOrBefore.ToUniversalTime()) return next;
            next = candidate;
        }
    }

    private static WeeklyScheduleOccurrence Resolve(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        var invalidAdjusted = false;
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
            invalidAdjusted = true;
        }

        var ambiguous = zone.IsAmbiguousTime(local);
        // A larger UTC offset maps the duplicated wall-clock time to the earlier UTC instant.
        var offset = ambiguous ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        var utc = new DateTimeOffset(local, offset).ToUniversalTime();
        var localDate = DateOnly.FromDateTime(local);
        var daysSinceMonday = ((int)localDate.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var currentMonday = localDate.AddDays(-daysSinceMonday);
        var weekStart = currentMonday.AddDays(-7);
        return new(local, utc, weekStart, weekStart.AddDays(6), invalidAdjusted, ambiguous);
    }

    private static TimeZoneInfo ResolveZone(string timeZoneId)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim()); }
        catch (TimeZoneNotFoundException) { throw new DomainValidationException($"Time zone '{timeZoneId}' is invalid."); }
        catch (InvalidTimeZoneException) { throw new DomainValidationException($"Time zone '{timeZoneId}' is invalid."); }
    }
}
