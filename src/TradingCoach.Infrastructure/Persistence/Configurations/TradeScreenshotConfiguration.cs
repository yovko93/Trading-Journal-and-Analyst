using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeScreenshotConfiguration : IEntityTypeConfiguration<TradeScreenshot>
{
    public void Configure(EntityTypeBuilder<TradeScreenshot> builder)
    {
        builder.ToTable(
            "trade_screenshots",
            table => table.HasCheckConstraint(
                "ck_trade_screenshots_file_size_non_negative",
                "file_size IS NULL OR file_size >= 0"));
        builder.HasKey(screenshot => screenshot.Id);
        builder.Property(screenshot => screenshot.ScreenshotType).HasConversion<string>().HasMaxLength(24);
        builder.Property(screenshot => screenshot.StoragePath).HasMaxLength(1024).IsRequired();
        builder.Property(screenshot => screenshot.OriginalFileName).HasMaxLength(260);
        builder.Property(screenshot => screenshot.ContentType).HasMaxLength(128);
        builder.Property(screenshot => screenshot.Description).HasMaxLength(2000);
        builder.HasIndex(screenshot => new { screenshot.TradeId, screenshot.CreatedAt });
    }
}
