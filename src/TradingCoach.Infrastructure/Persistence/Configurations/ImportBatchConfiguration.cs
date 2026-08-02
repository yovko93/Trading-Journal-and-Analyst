using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable(
            "import_batches",
            table => table.HasCheckConstraint(
                "ck_import_batches_counters_non_negative",
                "total_rows >= 0 AND imported_rows >= 0 AND skipped_rows >= 0 AND failed_rows >= 0"));
        builder.HasKey(batch => batch.Id);
        builder.Property(batch => batch.Source).HasConversion<string>().HasMaxLength(40);
        builder.Property(batch => batch.OriginalFileName).HasMaxLength(260).IsRequired();
        builder.Property(batch => batch.FileHash).HasMaxLength(128);
        builder.Property(batch => batch.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(batch => batch.ErrorSummary).HasMaxLength(4000);
        builder.HasIndex(batch => new { batch.TradingAccountId, batch.CreatedAt });
        builder.HasIndex(batch => batch.Status);
        builder.HasIndex(batch => new { batch.TradingAccountId, batch.Source, batch.FileHash })
            .IsUnique()
            .HasFilter("file_hash IS NOT NULL AND status <> 'Failed'");
    }
}
