using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewConfiguration : IEntityTypeConfiguration<WeeklyReview>
{
    public void Configure(EntityTypeBuilder<WeeklyReview> builder)
    {
        builder.ToTable(
            "weekly_reviews",
            table =>
            {
                table.HasCheckConstraint("ck_weekly_reviews_date_range", "week_end_date >= week_start_date");
                table.HasCheckConstraint("ck_weekly_reviews_period_range", "period_end_utc > period_start_utc");
                table.HasCheckConstraint(
                    "ck_weekly_reviews_performance_score",
                    "performance_score IS NULL OR performance_score BETWEEN 0 AND 100");
                table.HasCheckConstraint(
                    "ck_weekly_reviews_trade_counts",
                    "trade_count >= 0 AND winning_trade_count >= 0 AND losing_trade_count >= 0 AND breakeven_trade_count >= 0");
            });
        builder.HasKey(review => review.Id);
        builder.Property(review => review.TimeZoneId).HasMaxLength(128).IsRequired();
        builder.Property(review => review.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(review => review.CalculationVersion).HasMaxLength(64).IsRequired();
        builder.Property(review => review.InputHash).HasMaxLength(64).IsRequired();
        Money(builder, review => review.GrossProfit);
        Money(builder, review => review.GrossLoss);
        Money(builder, review => review.NetProfitLoss);
        Rate(builder, review => review.WinRate);
        Rate(builder, review => review.LossRate);
        Rate(builder, review => review.BreakevenRate);
        Money(builder, review => review.AverageWinner);
        Money(builder, review => review.AverageLoser);
        Rate(builder, review => review.PayoffRatio);
        Rate(builder, review => review.ProfitFactor);
        Money(builder, review => review.Expectancy);
        Rate(builder, review => review.AverageRMultiple);
        Rate(builder, review => review.MedianRMultiple);
        Rate(builder, review => review.BestRMultiple);
        Rate(builder, review => review.WorstRMultiple);
        Money(builder, review => review.MaximumDrawdown);
        Rate(builder, review => review.MaximumDrawdownPercent);
        builder.Property(review => review.AverageTradeDurationMinutes).HasPrecision(18, 4);
        builder.Property(review => review.MedianTradeDurationMinutes).HasPrecision(18, 4);
        Rate(builder, review => review.PlanAdherenceRate);
        Money(builder, review => review.LargestWinner);
        Money(builder, review => review.LargestLoser);
        builder.Property(review => review.Summary).HasMaxLength(8000);
        builder.Property(review => review.StrongestSetup).HasMaxLength(256);
        builder.Property(review => review.WeakestSetup).HasMaxLength(256);
        builder.Property(review => review.RecommendedFocus).HasMaxLength(4000);
        builder.Property(review => review.RiskRecommendation).HasMaxLength(4000);
        builder.Property(review => review.RawAnalysisJson).HasColumnType("jsonb");
        builder.Property(review => review.WarningsJson).HasColumnType("jsonb");
        builder.Property(review => review.FailureReason).HasMaxLength(1000);
        builder.Property(review => review.StaleReason).HasMaxLength(500);
        builder.HasIndex(review => new { review.TradingAccountId, review.WeekStartDate, review.TimeZoneId })
            .IsUnique();
        builder.HasIndex(review => new { review.TradingAccountId, review.PeriodStartUtc, review.PeriodEndUtc });
        builder.HasIndex(review => review.Status);
        builder.HasIndex(review => new { review.TradingAccountId, review.IsStale });

        builder.HasMany(review => review.Findings)
            .WithOne(finding => finding.WeeklyReview)
            .HasForeignKey(finding => finding.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(review => review.TradeSnapshots)
            .WithOne(snapshot => snapshot.WeeklyReview)
            .HasForeignKey(snapshot => snapshot.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(review => review.Breakdowns)
            .WithOne(breakdown => breakdown.WeeklyReview)
            .HasForeignKey(breakdown => breakdown.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(review => review.EquityPoints)
            .WithOne(point => point.WeeklyReview)
            .HasForeignKey(point => point.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(review => review.AiAnalyses)
            .WithOne(analysis => analysis.WeeklyReview)
            .HasForeignKey(analysis => analysis.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(review => review.Findings).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(review => review.TradeSnapshots).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(review => review.Breakdowns).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(review => review.EquityPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(review => review.AiAnalyses).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void Money<TProperty>(
        EntityTypeBuilder<WeeklyReview> builder,
        System.Linq.Expressions.Expression<Func<WeeklyReview, TProperty>> property) =>
        builder.Property(property).HasPrecision(18, 2);

    private static void Rate<TProperty>(
        EntityTypeBuilder<WeeklyReview> builder,
        System.Linq.Expressions.Expression<Func<WeeklyReview, TProperty>> property) =>
        builder.Property(property).HasPrecision(12, 6);
}
