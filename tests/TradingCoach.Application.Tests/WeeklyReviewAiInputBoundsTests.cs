using FluentAssertions;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyReviewAiInputBoundsTests
{
    [Fact]
    public void UnicodeTruncationCountsScalarsAndNeverSplitsSurrogatePairs()
    {
        var result = WeeklyReviewAiInputService.TruncateScalars("A😀БC", 3);

        result.Value.Should().Be("A😀Б");
        result.Value.Should().NotContain("\uFFFD");
        result.ScalarCount.Should().Be(3);
        result.WasTruncated.Should().BeTrue();
    }

    [Fact]
    public void UnicodeTextWithinLimitIsUnchanged()
    {
        var result = WeeklyReviewAiInputService.TruncateScalars("План 😀", 10);

        result.Value.Should().Be("План 😀");
        result.WasTruncated.Should().BeFalse();
        result.ScalarCount.Should().Be(6);
    }

    [Fact]
    public void ZeroBudgetProducesDeterministicEmptyTruncatedValue()
    {
        WeeklyReviewAiInputService.TruncateScalars("text", 0)
            .Should().Be((string.Empty, true, 0));
    }
}
