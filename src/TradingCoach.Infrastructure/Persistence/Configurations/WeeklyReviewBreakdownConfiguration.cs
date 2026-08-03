using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewBreakdownConfiguration : IEntityTypeConfiguration<WeeklyReviewBreakdown>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewBreakdown> builder)
    {
        builder.ToTable("weekly_review_breakdowns");
        builder.HasKey(breakdown => breakdown.Id);
        builder.Property(breakdown => breakdown.Dimension).HasConversion<string>().HasMaxLength(24);
        builder.Property(breakdown => breakdown.Key).HasMaxLength(160).IsRequired();
        builder.Property(breakdown => breakdown.DisplayName).HasMaxLength(160).IsRequired();
        builder.Property(breakdown => breakdown.NetProfitLoss).HasPrecision(18, 2);
        builder.Property(breakdown => breakdown.GrossProfit).HasPrecision(18, 2);
        builder.Property(breakdown => breakdown.GrossLoss).HasPrecision(18, 2);
        builder.Property(breakdown => breakdown.WinRate).HasPrecision(12, 6);
        builder.Property(breakdown => breakdown.ProfitFactor).HasPrecision(12, 6);
        builder.Property(breakdown => breakdown.Expectancy).HasPrecision(18, 2);
        builder.Property(breakdown => breakdown.AverageNetProfitLoss).HasPrecision(18, 2);
        builder.Property(breakdown => breakdown.AverageRMultiple).HasPrecision(12, 6);
        builder.Property(breakdown => breakdown.PlanAdherenceRate).HasPrecision(12, 6);
        builder.HasIndex(breakdown => new { breakdown.WeeklyReviewId, breakdown.Dimension });
        builder.HasIndex(breakdown => new { breakdown.WeeklyReviewId, breakdown.Dimension, breakdown.Key })
            .IsUnique();
    }
}
