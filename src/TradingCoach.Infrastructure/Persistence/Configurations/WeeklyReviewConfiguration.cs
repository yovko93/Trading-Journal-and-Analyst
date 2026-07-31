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
                table.HasCheckConstraint(
                    "ck_weekly_reviews_date_range",
                    "week_end_date >= week_start_date");
                table.HasCheckConstraint(
                    "ck_weekly_reviews_performance_score",
                    "performance_score IS NULL OR performance_score BETWEEN 0 AND 100");
            });
        builder.HasKey(review => review.Id);
        builder.Property(review => review.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(review => review.NetProfitLoss).HasPrecision(18, 2);
        builder.Property(review => review.WinRate).HasPrecision(10, 4);
        builder.Property(review => review.ProfitFactor).HasPrecision(10, 4);
        builder.Property(review => review.Expectancy).HasPrecision(18, 2);
        builder.Property(review => review.AverageRMultiple).HasPrecision(10, 4);
        builder.Property(review => review.MaximumDrawdown).HasPrecision(18, 2);
        builder.Property(review => review.Summary).HasMaxLength(8000);
        builder.Property(review => review.StrongestSetup).HasMaxLength(256);
        builder.Property(review => review.WeakestSetup).HasMaxLength(256);
        builder.Property(review => review.RecommendedFocus).HasMaxLength(4000);
        builder.Property(review => review.RiskRecommendation).HasMaxLength(4000);
        builder.Property(review => review.RawAnalysisJson).HasColumnType("jsonb");
        builder.HasIndex(review => new { review.TradingAccountId, review.WeekStartDate }).IsUnique();

        builder.HasMany(review => review.Findings)
            .WithOne(finding => finding.WeeklyReview)
            .HasForeignKey(finding => finding.WeeklyReviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(review => review.Findings).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
