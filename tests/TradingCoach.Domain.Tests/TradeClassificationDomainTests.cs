using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class TradeClassificationDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    [Fact]
    public void NewTradeIsUnreviewedWithOpaqueMetadataVersion()
    {
        var trade = CreateTrade();
        trade.ReviewStatus.Should().Be(TradeReviewStatus.Unreviewed);
        trade.MetadataVersion.Should().NotBeEmpty();
    }

    [Fact]
    public void SupportedReviewTransitionsSucceed()
    {
        var trade = CreateTrade();
        Apply(trade, TradeReviewStatus.InReview);
        Apply(trade, TradeReviewStatus.Reviewed);
        trade.ReviewedAt.Should().Be(Now);
        Apply(trade, TradeReviewStatus.InReview);
        trade.ReviewedAt.Should().BeNull();
    }

    [Fact]
    public void InvalidReviewTransitionIsRejected()
    {
        var trade = CreateTrade();
        var act = () => Apply(trade, TradeReviewStatus.Frozen);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void OrdinaryEditOfFrozenTradeIsRejected()
    {
        var trade = CreateTrade();
        Apply(trade, TradeReviewStatus.Reviewed);
        trade.Freeze(UserId, Now.AddMinutes(1));
        var act = () => Apply(trade, TradeReviewStatus.Reviewed);
        act.Should().Throw<DomainValidationException>().WithMessage("*unfrozen*");
    }

    [Fact]
    public void UnfreezeRequiresReason()
    {
        var trade = CreateTrade(); Apply(trade, TradeReviewStatus.Reviewed); trade.Freeze(UserId, Now);
        var act = () => trade.Unfreeze("short", UserId, Now.AddMinutes(1));
        act.Should().Throw<DomainValidationException>().WithMessage("*10*500*");
    }

    [Fact]
    public void UnfreezeClearsCurrentFrozenTimestampButPreservesReviewedState()
    {
        var trade = CreateTrade(); Apply(trade, TradeReviewStatus.Reviewed); trade.Freeze(UserId, Now);
        trade.Unfreeze("Correcting the setup classification", UserId, Now.AddMinutes(2));
        trade.ReviewStatus.Should().Be(TradeReviewStatus.Reviewed);
        trade.FrozenAt.Should().BeNull();
        trade.ReviewedAt.Should().Be(Now.AddMinutes(2));
    }

    [Fact]
    public void NegativePlannedRiskIsRejected()
    {
        var trade = CreateTrade();
        var act = () => Apply(trade, TradeReviewStatus.InReview, plannedRisk: -1m);
        act.Should().Throw<DomainValidationException>().WithMessage("*risk*negative*");
    }

    [Fact]
    public void NonPositiveStopIsRejected()
    {
        var trade = CreateTrade();
        var act = () => Apply(trade, TradeReviewStatus.InReview, stop: 0m);
        act.Should().Throw<DomainValidationException>().WithMessage("*stop*positive*");
    }

    [Fact]
    public void NonPositiveTargetIsRejected()
    {
        var trade = CreateTrade();
        var act = () => Apply(trade, TradeReviewStatus.InReview, target: -1m);
        act.Should().Throw<DomainValidationException>().WithMessage("*target*positive*");
    }

    [Fact]
    public void SetupRejectsEmptyNameAndNormalizesValidName()
    {
        var invalid = () => new TradingSetup(UserId, " ", null, null, null, null, null, Now);
        invalid.Should().Throw<DomainValidationException>();
        var setup = new TradingSetup(UserId, "  Opening Drive  ", null, null, null, null, null, Now);
        setup.Name.Should().Be("Opening Drive");
        setup.NormalizedName.Should().Be("OPENING DRIVE");
    }

    [Fact]
    public void MistakeRejectsEmptyName()
    {
        var act = () => new TradingMistake(UserId, " ", null, MistakeCategory.Other, MistakeSeverity.Low, Now);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void DuplicateMistakeAssignmentIsRejected()
    {
        var trade = CreateTrade(); var id = Guid.NewGuid();
        trade.AddMistake(new TradeMistake(trade.Id, id, MistakeSeverity.Medium, null, Now));
        var act = () => trade.AddMistake(new TradeMistake(trade.Id, id, MistakeSeverity.High, null, Now));
        act.Should().Throw<DomainValidationException>().WithMessage("*already assigned*");
    }

    [Fact]
    public void ClassificationChangeRotatesMetadataVersion()
    {
        var trade = CreateTrade(); var original = trade.MetadataVersion;
        Apply(trade, TradeReviewStatus.InReview);
        trade.MetadataVersion.Should().NotBe(original);
        trade.ClassificationUpdatedAt.Should().Be(Now);
    }

    private static void Apply(Trade trade, TradeReviewStatus status, decimal? plannedRisk = null,
        decimal? stop = null, decimal? target = null) =>
        trade.ApplyClassification(null, null, TradingSession.NewYorkAm, MarketBias.Bullish, true,
            plannedRisk, stop, target, null, null, status, UserId, Now);

    private static Trade CreateTrade() => new(Guid.NewGuid(), "NQ", "NQU6", TradeDirection.Long,
        Now.AddHours(-1), null, null, null, TradingSession.Unknown, MarketBias.Unknown,
        false, null, null, Now.AddHours(-1));
}
