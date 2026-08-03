using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeConfiguration : IEntityTypeConfiguration<Trade>
{
    public void Configure(EntityTypeBuilder<Trade> builder)
    {
        builder.ToTable("trades");
        builder.HasKey(trade => trade.Id);
        builder.Property(trade => trade.Instrument).HasMaxLength(32).IsRequired();
        builder.Property(trade => trade.ContractSymbol).HasMaxLength(48);
        builder.Property(trade => trade.Direction).HasConversion<string>().HasMaxLength(16);
        builder.Property(trade => trade.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(trade => trade.ReviewStatus).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(TradingCoach.Domain.Enums.TradeReviewStatus.Unreviewed);
        builder.Property(trade => trade.MetadataVersion).IsConcurrencyToken()
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(trade => trade.InitialStopPrice).HasPrecision(18, 6);
        builder.Property(trade => trade.PlannedTargetPrice).HasPrecision(18, 6);
        builder.Property(trade => trade.PlannedRiskAmount).HasPrecision(18, 2);
        builder.Property(trade => trade.GrossProfitLoss).HasPrecision(18, 2);
        builder.Property(trade => trade.NetProfitLoss).HasPrecision(18, 2);
        builder.Property(trade => trade.Commission).HasPrecision(18, 2);
        builder.Property(trade => trade.Fees).HasPrecision(18, 2);
        builder.Property(trade => trade.RMultiple).HasPrecision(10, 4);
        builder.Property(trade => trade.Session).HasConversion<string>().HasMaxLength(32);
        builder.Property(trade => trade.HigherTimeframeBias).HasConversion<string>().HasMaxLength(16);
        builder.Property(trade => trade.SetupName).HasMaxLength(120);
        builder.Property(trade => trade.Notes).HasMaxLength(8000);
        builder.Property(trade => trade.ClassificationNotes).HasMaxLength(4000);

        builder.HasIndex(trade => new { trade.TradingAccountId, trade.OpenedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.Status, trade.ClosedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.ContractSymbol, trade.OpenedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.ContractSymbol })
            .HasFilter("status = 'Open'");
        builder.HasIndex(trade => new { trade.Instrument, trade.OpenedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.ReviewStatus });
        builder.HasIndex(trade => trade.TradingSetupId);
        builder.HasIndex(trade => trade.ClassificationUpdatedAt);

        builder.HasOne(trade => trade.TradingSetup)
            .WithMany(setup => setup.Trades)
            .HasForeignKey(trade => trade.TradingSetupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(trade => trade.Executions)
            .WithOne(execution => execution.Trade)
            .HasForeignKey(execution => execution.TradeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(trade => trade.JournalEntries)
            .WithOne(entry => entry.Trade)
            .HasForeignKey(entry => entry.TradeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(trade => trade.Screenshots)
            .WithOne(screenshot => screenshot.Trade)
            .HasForeignKey(screenshot => screenshot.TradeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(trade => trade.TradeTags)
            .WithOne(tradeTag => tradeTag.Trade)
            .HasForeignKey(tradeTag => tradeTag.TradeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(trade => trade.TradeMistakes)
            .WithOne(mistake => mistake.Trade)
            .HasForeignKey(mistake => mistake.TradeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(trade => trade.ChangeAudits)
            .WithOne(audit => audit.Trade)
            .HasForeignKey(audit => audit.TradeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(trade => trade.Executions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.JournalEntries).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.Screenshots).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.TradeTags).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.TradeMistakes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.ChangeAudits).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.WeeklyReviewSnapshots).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
