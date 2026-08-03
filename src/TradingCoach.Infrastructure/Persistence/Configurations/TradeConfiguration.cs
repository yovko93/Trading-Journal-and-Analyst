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

        builder.HasIndex(trade => new { trade.TradingAccountId, trade.OpenedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.Status, trade.ClosedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.ContractSymbol, trade.OpenedAt });
        builder.HasIndex(trade => new { trade.TradingAccountId, trade.ContractSymbol })
            .HasFilter("status = 'Open'");
        builder.HasIndex(trade => new { trade.Instrument, trade.OpenedAt });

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

        builder.Navigation(trade => trade.Executions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.JournalEntries).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.Screenshots).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(trade => trade.TradeTags).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
