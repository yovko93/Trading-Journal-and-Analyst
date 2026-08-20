using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyScheduleCalculatorTests
{
    private static readonly WeeklyScheduleCalculator Calculator = new();
    private static readonly DateTimeOffset CreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NormalMondayScheduleUsesConfiguredIanaZone()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 23, 12, 0, 0, TimeSpan.Zero));

        occurrence.LocalDateTime.Should().Be(new DateTime(2026, 8, 24, 8, 0, 0));
        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 8, 24, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void ReviewPeriodIsPreviousCompletedMondayToSunday()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 23, 12, 0, 0, TimeSpan.Zero));

        occurrence.WeekStartDate.Should().Be(new DateOnly(2026, 8, 17));
        occurrence.WeekEndDate.Should().Be(new DateOnly(2026, 8, 23));
    }

    [Fact]
    public void TimeZoneConversionIsIndependentOfServerLocalTime()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings("Europe/Sofia"),
            new DateTimeOffset(2026, 8, 23, 12, 0, 0, TimeSpan.Zero));

        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 8, 24, 5, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void SpringDstGapMovesToFirstValidInstant()
    {
        var occurrence = Calculator.GetNextOccurrence(
            Settings(runDay: DayOfWeek.Sunday, runTime: new TimeOnly(2, 30)),
            new DateTimeOffset(2026, 3, 7, 12, 0, 0, TimeSpan.Zero));

        occurrence.WasInvalidLocalTimeAdjusted.Should().BeTrue();
        occurrence.LocalDateTime.Should().Be(new DateTime(2026, 3, 8, 3, 0, 0));
        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void FallDstOverlapChoosesEarlierOccurrence()
    {
        var occurrence = Calculator.GetNextOccurrence(
            Settings(runDay: DayOfWeek.Sunday, runTime: new TimeOnly(1, 30)),
            new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero));

        occurrence.WasAmbiguousLocalTime.Should().BeTrue();
        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void InvalidIanaZoneIsRejected()
    {
        var action = () => Calculator.GetNextOccurrence(Settings("Not/AZone"), CreatedAt);

        action.Should().Throw<DomainValidationException>().WithMessage("*Time zone*");
    }

    [Fact]
    public void FromAtExactOccurrenceAdvancesToFollowingWeek()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 24, 12, 0, 0, TimeSpan.Zero));

        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void MostRecentOccurrenceFindsMissedSchedule()
    {
        var occurrence = Calculator.GetMostRecentOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 24, 12, 15, 0, TimeSpan.Zero));

        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 8, 24, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void MostRecentOccurrenceBeforeScheduleReturnsPriorWeek()
    {
        var occurrence = Calculator.GetMostRecentOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 24, 11, 59, 0, TimeSpan.Zero));

        occurrence.ScheduledForUtc.Should().Be(new DateTimeOffset(2026, 8, 17, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void SelectedReviewNeverIncludesScheduleDayCurrentWeek()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings(),
            new DateTimeOffset(2026, 8, 23, 23, 0, 0, TimeSpan.Zero));

        (occurrence.WeekEndDate < DateOnly.FromDateTime(occurrence.LocalDateTime)).Should().BeTrue();
    }

    [Fact]
    public void RepeatedCalculationIsDeterministic()
    {
        var settings = Settings();
        var from = new DateTimeOffset(2026, 8, 20, 17, 42, 0, TimeSpan.Zero);

        Calculator.GetNextOccurrence(settings, from).Should().Be(Calculator.GetNextOccurrence(settings, from));
    }

    [Fact]
    public void ResolvedOccurrenceHasUtcOffset()
    {
        var occurrence = Calculator.GetNextOccurrence(Settings(), CreatedAt);

        occurrence.ScheduledForUtc.Offset.Should().Be(TimeSpan.Zero);
    }

    private static WeeklyReviewAutomationSettings Settings(
        string timeZone = "America/New_York", DayOfWeek runDay = DayOfWeek.Monday,
        TimeOnly? runTime = null)
    {
        var settings = new WeeklyReviewAutomationSettings(Guid.NewGuid(), CreatedAt);
        settings.Update(false, timeZone, runDay, runTime ?? new TimeOnly(8, 0), true, true,
            WeeklyReviewAiOutputLanguage.Bulgarian, true, true, false, true, true, false,
            false, null, 3, CreatedAt);
        return settings;
    }
}
