using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeChangeAuditConfiguration : IEntityTypeConfiguration<TradeChangeAudit>
{
    public void Configure(EntityTypeBuilder<TradeChangeAudit> builder)
    {
        builder.ToTable("trade_change_audits");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.ChangeType).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.ChangedFieldsJson).HasColumnType("jsonb").IsRequired();
        builder.Property(value => value.PreviousValuesJson).HasColumnType("jsonb");
        builder.Property(value => value.NewValuesJson).HasColumnType("jsonb");
        builder.Property(value => value.Reason).HasMaxLength(1000);
        builder.HasIndex(value => new { value.TradeId, value.CreatedAt });
        builder.HasIndex(value => new { value.TradingAccountId, value.CreatedAt });
        builder.HasIndex(value => new { value.UserId, value.CreatedAt });
    }
}
