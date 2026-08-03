using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyPeriodResolverTests
{
    [Fact]
    public void ResolvesMondayThroughExclusiveNextMonday()
    {
        var period = WeeklyPeriodResolver.Resolve(new DateOnly(2026, 7, 27), "America/New_York");

        period.WeekEndDate.Should().Be(new DateOnly(2026, 8, 2));
        period.PeriodStartUtc.Should().Be(new DateTimeOffset(2026, 7, 27, 4, 0, 0, TimeSpan.Zero));
        period.PeriodEndUtc.Should().Be(new DateTimeOffset(2026, 8, 3, 4, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void DaylightSavingTransitionWeekUsesIndependentBoundaryOffsets()
    {
        var period = WeeklyPeriodResolver.Resolve(new DateOnly(2026, 10, 26), "America/New_York");

        period.PeriodStartUtc.Offset.Should().Be(TimeSpan.Zero);
        (period.PeriodEndUtc - period.PeriodStartUtc).Should().Be(TimeSpan.FromHours(169));
    }

    [Fact]
    public void RejectsInvalidZoneAndNonMonday()
    {
        FluentActions.Invoking(() => WeeklyPeriodResolver.Resolve(new DateOnly(2026, 7, 27), "Not/AZone"))
            .Should().Throw<DomainValidationException>();
        FluentActions.Invoking(() => WeeklyPeriodResolver.Resolve(new DateOnly(2026, 7, 28), "UTC"))
            .Should().Throw<DomainValidationException>().WithMessage("*Monday*");
    }

    [Fact]
    public void BoundariesUseInclusiveStartAndExclusiveEndSemantics()
    {
        var period = WeeklyPeriodResolver.Resolve(new DateOnly(2026, 7, 27), "UTC");
        var values = new[] { period.PeriodStartUtc, period.PeriodEndUtc.AddTicks(-1), period.PeriodEndUtc };

        values.Where(value => value >= period.PeriodStartUtc && value < period.PeriodEndUtc)
            .Should().Equal(period.PeriodStartUtc, period.PeriodEndUtc.AddTicks(-1));
    }
}
