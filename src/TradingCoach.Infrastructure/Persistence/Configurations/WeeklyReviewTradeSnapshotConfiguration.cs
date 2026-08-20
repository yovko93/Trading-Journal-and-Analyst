using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewTradeSnapshotConfiguration
    : IEntityTypeConfiguration<WeeklyReviewTradeSnapshot>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewTradeSnapshot> builder)
    {
        builder.ToTable("weekly_review_trade_snapshots");
        builder.HasKey(snapshot => snapshot.Id);
        builder.Property(snapshot => snapshot.Instrument).HasMaxLength(32).IsRequired();
        builder.Property(snapshot => snapshot.ContractSymbol).HasMaxLength(48);
        builder.Property(snapshot => snapshot.Direction).HasConversion<string>().HasMaxLength(16);
        builder.Property(snapshot => snapshot.Session).HasConversion<string>().HasMaxLength(32);
        builder.Property(snapshot => snapshot.HigherTimeframeBias).HasConversion<string>().HasMaxLength(16);
        builder.Property(snapshot => snapshot.SetupName).HasMaxLength(120);
        builder.Property(snapshot => snapshot.EnteredQuantity).HasPrecision(18, 4);
        builder.Property(snapshot => snapshot.ExitedQuantity).HasPrecision(18, 4);
        builder.Property(snapshot => snapshot.AverageEntryPrice).HasPrecision(18, 6);
        builder.Property(snapshot => snapshot.AverageExitPrice).HasPrecision(18, 6);
        builder.Property(snapshot => snapshot.GrossProfitLoss).HasPrecision(18, 2);
        builder.Property(snapshot => snapshot.Commission).HasPrecision(18, 2);
        builder.Property(snapshot => snapshot.Fees).HasPrecision(18, 2);
        builder.Property(snapshot => snapshot.NetProfitLoss).HasPrecision(18, 2);
        builder.Property(snapshot => snapshot.PlannedRiskAmount).HasPrecision(18, 2);
        builder.Property(snapshot => snapshot.RMultiple).HasPrecision(12, 6);
        builder.Property(snapshot => snapshot.DurationMinutes).HasPrecision(18, 4);
        builder.Property(snapshot => snapshot.PrimaryEmotion).HasConversion<string>().HasMaxLength(24);
        builder.Property(snapshot => snapshot.TagsJson).HasColumnType("jsonb");
        builder.Property(snapshot => snapshot.MistakesJson).HasColumnType("jsonb");
        builder.Property(snapshot => snapshot.Notes).HasMaxLength(2000);
        builder.Property(snapshot => snapshot.JournalExcerpt).HasMaxLength(2000);
        builder.Property(snapshot => snapshot.ClassificationNotes).HasMaxLength(2000);
        builder.Property(snapshot => snapshot.SetupDescription).HasMaxLength(2000);
        builder.HasIndex(snapshot => new { snapshot.WeeklyReviewId, snapshot.ClosedAt });
        builder.HasIndex(snapshot => new { snapshot.WeeklyReviewId, snapshot.Instrument });
        builder.HasIndex(snapshot => new { snapshot.WeeklyReviewId, snapshot.SetupName });
        builder.HasIndex(snapshot => new { snapshot.WeeklyReviewId, snapshot.TradeId }).IsUnique();
        builder.HasOne(snapshot => snapshot.Trade)
            .WithMany(trade => trade.WeeklyReviewSnapshots)
            .HasForeignKey(snapshot => snapshot.TradeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
