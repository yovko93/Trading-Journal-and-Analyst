using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException($"{DisplayName(name)} cannot be empty.");
        }

        return value.Trim();
    }

    public static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static Guid NotEmpty(Guid value, string name)
    {
        if (value == Guid.Empty)
        {
            throw new DomainValidationException($"{DisplayName(name)} cannot be empty.");
        }

        return value;
    }

    public static decimal Positive(decimal value, string name)
    {
        if (value <= 0)
        {
            throw new DomainValidationException($"{DisplayName(name)} must be greater than zero.");
        }

        return value;
    }

    public static decimal NonNegative(decimal value, string name)
    {
        if (value < 0)
        {
            throw new DomainValidationException($"{DisplayName(name)} cannot be negative.");
        }

        return value;
    }

    public static int NonNegative(int value, string name)
    {
        if (value < 0)
        {
            throw new DomainValidationException($"{DisplayName(name)} cannot be negative.");
        }

        return value;
    }

    public static int? Score(int? value, int minimum, int maximum, string name)
    {
        if (value is not null && (value < minimum || value > maximum))
        {
            throw new DomainValidationException(
                $"{DisplayName(name)} must be between {minimum} and {maximum}.");
        }

        return value;
    }

    public static T Defined<T>(T value, string name)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainValidationException($"{DisplayName(name)} is invalid.");
        }

        return value;
    }

    public static DateTimeOffset Utc(DateTimeOffset value) => value.ToUniversalTime();

    private static string DisplayName(string name) =>
        char.ToUpperInvariant(name[0]) + name[1..];
}
