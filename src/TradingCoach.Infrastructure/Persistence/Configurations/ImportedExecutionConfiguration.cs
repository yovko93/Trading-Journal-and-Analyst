using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class ImportedExecutionConfiguration : IEntityTypeConfiguration<ImportedExecution>
{
    public void Configure(EntityTypeBuilder<ImportedExecution> builder)
    {
        builder.ToTable(
            "imported_executions",
            table =>
            {
                table.HasCheckConstraint("ck_imported_executions_source_row_positive", "source_row_number > 0");
                table.HasCheckConstraint("ck_imported_executions_price_positive", "price > 0");
                table.HasCheckConstraint("ck_imported_executions_quantity_positive", "quantity > 0");
                table.HasCheckConstraint(
                    "ck_imported_executions_costs_non_negative",
                    "commission >= 0 AND fees >= 0");
            });

        builder.HasKey(execution => execution.Id);
        builder.Property(execution => execution.Instrument).HasMaxLength(32).IsRequired();
        builder.Property(execution => execution.ContractSymbol).HasMaxLength(48);
        builder.Property(execution => execution.Side).HasConversion<string>().HasMaxLength(16);
        builder.Property(execution => execution.Price).HasPrecision(18, 6);
        builder.Property(execution => execution.Quantity).HasPrecision(18, 4);
        builder.Property(execution => execution.Commission).HasPrecision(18, 6);
        builder.Property(execution => execution.Fees).HasPrecision(18, 6);
        builder.Property(execution => execution.ExternalExecutionId).HasMaxLength(160);
        builder.Property(execution => execution.ExternalOrderId).HasMaxLength(160);
        builder.Property(execution => execution.SourceExecutionKey).HasMaxLength(64).IsRequired();
        builder.Property(execution => execution.SourceRowHash).HasMaxLength(64).IsRequired();
        builder.Property(execution => execution.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(execution => execution.ErrorCode).HasMaxLength(80);
        builder.Property(execution => execution.ErrorMessage).HasMaxLength(2000);
        builder.Property(execution => execution.RawDataJson).HasColumnType("jsonb").IsRequired();

        builder.HasIndex(execution => new { execution.ImportBatchId, execution.SourceRowNumber });
        builder.HasIndex(execution => new
        {
            execution.TradingAccountId,
            execution.ContractSymbol,
            execution.ExecutedAt,
        });
        builder.HasIndex(execution => execution.SourceExecutionKey);
        builder.HasIndex(execution => new { execution.TradingAccountId, execution.SourceExecutionKey })
            .IsUnique()
            .HasFilter("status <> 'Duplicate'");

        builder.HasOne(execution => execution.ImportBatch)
            .WithMany(batch => batch.ImportedExecutions)
            .HasForeignKey(execution => execution.ImportBatchId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(execution => execution.TradingAccount)
            .WithMany(account => account.ImportedExecutions)
            .HasForeignKey(execution => execution.TradingAccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(execution => execution.Trade)
            .WithMany()
            .HasForeignKey(execution => execution.TradeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(execution => execution.PrimaryTradeExecution)
            .WithMany()
            .HasForeignKey(execution => execution.TradeExecutionId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(execution => execution.GeneratedExecutions)
            .WithOne(generated => generated.ImportedExecution)
            .HasForeignKey(generated => generated.ImportedExecutionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(execution => execution.GeneratedExecutions)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
