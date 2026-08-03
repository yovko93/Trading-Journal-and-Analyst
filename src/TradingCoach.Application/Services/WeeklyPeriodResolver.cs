using TradingCoach.Application.Models;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public static class WeeklyPeriodResolver
{
    public static WeeklyPeriod Resolve(DateOnly weekStartDate, string timeZoneId)
    {
        if (weekStartDate.DayOfWeek != DayOfWeek.Monday)
        {
            throw new DomainValidationException("WeekStartDate must be a Monday.");
        }

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new DomainValidationException("TimeZoneId is required.");
        }

        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            throw new DomainValidationException($"Time zone '{timeZoneId}' is invalid.");
        }
        catch (InvalidTimeZoneException)
        {
            throw new DomainValidationException($"Time zone '{timeZoneId}' is invalid.");
        }

        var weekEndDate = weekStartDate.AddDays(6);
        var exclusiveEndDate = weekStartDate.AddDays(7);
        return new(
            weekStartDate,
            weekEndDate,
            timeZone.Id,
            ToUtc(weekStartDate, timeZone),
            ToUtc(exclusiveEndDate, timeZone),
            timeZone);
    }

    private static DateTimeOffset ToUtc(DateOnly date, TimeZoneInfo timeZone)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(local))
        {
            throw new DomainValidationException(
                $"The weekly boundary {local:yyyy-MM-dd HH:mm:ss} is invalid in {timeZone.Id}.");
        }

        var offset = timeZone.IsAmbiguousTime(local)
            ? timeZone.GetAmbiguousTimeOffsets(local).Min()
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
