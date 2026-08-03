using System.Globalization;
using System.Text.RegularExpressions;

namespace TradingCoach.Infrastructure.Importing;

internal static partial class BrokerCsvTimestampParser
{
    public static (DateTimeOffset? Value, (string Code, string Message)? Error) Parse(
        string? value,
        string? sourceTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, ("TIMESTAMP_REQUIRED", "Execution timestamp is required."));
        }

        var trimmed = value.Trim();
        if (ExplicitOffset().IsMatch(trimmed))
        {
            return DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind,
                out var offsetTimestamp)
                ? (offsetTimestamp.ToUniversalTime(), null)
                : (null, ("INVALID_TIMESTAMP", "Execution timestamp is invalid."));
        }

        if (!DateTime.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var naiveTimestamp))
        {
            return (null, ("INVALID_TIMESTAMP", "Execution timestamp is invalid."));
        }

        if (string.IsNullOrWhiteSpace(sourceTimeZoneId))
        {
            return (null, (
                "SOURCE_TIME_ZONE_REQUIRED",
                "A source time zone is required when a timestamp has no UTC offset."));
        }

        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(sourceTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return (null, ("INVALID_SOURCE_TIME_ZONE", $"The source time zone '{sourceTimeZoneId}' is invalid."));
        }
        catch (InvalidTimeZoneException)
        {
            return (null, ("INVALID_SOURCE_TIME_ZONE", $"The source time zone '{sourceTimeZoneId}' is invalid."));
        }

        naiveTimestamp = DateTime.SpecifyKind(naiveTimestamp, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(naiveTimestamp))
        {
            return (null, ("INVALID_DST_TIMESTAMP", "The timestamp falls in a daylight-saving time gap."));
        }

        if (zone.IsAmbiguousTime(naiveTimestamp))
        {
            return (null, (
                "AMBIGUOUS_DST_TIMESTAMP",
                "The timestamp is ambiguous during a daylight-saving time transition; include an explicit offset."));
        }

        return (new DateTimeOffset(naiveTimestamp, zone.GetUtcOffset(naiveTimestamp)).ToUniversalTime(), null);
    }

    [GeneratedRegex("(?:Z|[+-]\\d{2}:?\\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitOffset();
}
