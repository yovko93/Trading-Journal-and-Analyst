using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewEquityPointConfiguration
    : IEntityTypeConfiguration<WeeklyReviewEquityPoint>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewEquityPoint> builder)
    {
        builder.ToTable("weekly_review_equity_points");
        builder.HasKey(point => point.Id);
        builder.Property(point => point.TradeNetProfitLoss).HasPrecision(18, 2);
        builder.Property(point => point.CumulativeNetProfitLoss).HasPrecision(18, 2);
        builder.Property(point => point.RunningPeak).HasPrecision(18, 2);
        builder.Property(point => point.Drawdown).HasPrecision(18, 2);
        builder.Property(point => point.DrawdownPercent).HasPrecision(12, 6);
        builder.HasIndex(point => new { point.WeeklyReviewId, point.Sequence }).IsUnique();
        builder.HasOne(point => point.WeeklyReviewTradeSnapshot)
            .WithMany()
            .HasForeignKey(point => point.WeeklyReviewTradeSnapshotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
