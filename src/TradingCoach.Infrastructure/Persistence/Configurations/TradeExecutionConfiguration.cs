using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeExecutionConfiguration : IEntityTypeConfiguration<TradeExecution>
{
    public void Configure(EntityTypeBuilder<TradeExecution> builder)
    {
        builder.ToTable(
            "trade_executions",
            table =>
            {
                table.HasCheckConstraint("ck_trade_executions_price_positive", "price > 0");
                table.HasCheckConstraint("ck_trade_executions_quantity_positive", "quantity > 0");
                table.HasCheckConstraint("ck_trade_executions_costs_non_negative", "commission >= 0 AND fees >= 0");
            });
        builder.HasKey(execution => execution.Id);
        builder.Property(execution => execution.ExternalExecutionId).HasMaxLength(160);
        builder.Property(execution => execution.Side).HasConversion<string>().HasMaxLength(16);
        builder.Property(execution => execution.Price).HasPrecision(18, 6);
        builder.Property(execution => execution.Quantity).HasPrecision(18, 4);
        builder.Property(execution => execution.Commission).HasPrecision(18, 2);
        builder.Property(execution => execution.Fees).HasPrecision(18, 2);
        builder.Property(execution => execution.ExecutionType).HasConversion<string>().HasMaxLength(24);
        builder.HasIndex(execution => new { execution.TradeId, execution.ExecutedAt });
        builder.HasIndex(execution => execution.ImportedExecutionId);
        builder.HasIndex(execution => new { execution.TradeId, execution.ExternalExecutionId })
            .IsUnique()
            .HasFilter("external_execution_id IS NOT NULL");
    }
}
