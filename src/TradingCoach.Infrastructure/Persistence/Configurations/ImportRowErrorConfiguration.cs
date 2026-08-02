using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class ImportRowErrorConfiguration : IEntityTypeConfiguration<ImportRowError>
{
    public void Configure(EntityTypeBuilder<ImportRowError> builder)
    {
        builder.ToTable(
            "import_row_errors",
            table => table.HasCheckConstraint(
                "ck_import_row_errors_source_row_positive",
                "source_row_number > 0"));
        builder.HasKey(error => error.Id);
        builder.Property(error => error.ErrorCode).HasMaxLength(80).IsRequired();
        builder.Property(error => error.ErrorMessage).HasMaxLength(2000).IsRequired();
        builder.Property(error => error.RawDataJson).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(error => new { error.ImportBatchId, error.SourceRowNumber });
        builder.HasOne(error => error.ImportBatch)
            .WithMany(batch => batch.RowErrors)
            .HasForeignKey(error => error.ImportBatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
