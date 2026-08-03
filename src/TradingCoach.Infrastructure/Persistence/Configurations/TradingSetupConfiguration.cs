using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradingSetupConfiguration : IEntityTypeConfiguration<TradingSetup>
{
    public void Configure(EntityTypeBuilder<TradingSetup> builder)
    {
        builder.ToTable("trading_setups");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Name).HasMaxLength(120).IsRequired();
        builder.Property(value => value.NormalizedName).HasMaxLength(120).IsRequired();
        builder.Property(value => value.Description).HasMaxLength(1000);
        builder.Property(value => value.EntryModel).HasMaxLength(4000);
        builder.Property(value => value.ConfirmationRules).HasMaxLength(4000);
        builder.Property(value => value.InvalidationRules).HasMaxLength(4000);
        builder.Property(value => value.TargetingRules).HasMaxLength(4000);
        builder.HasIndex(value => new { value.UserId, value.NormalizedName }).IsUnique();
        builder.HasIndex(value => new { value.UserId, value.IsArchived });
        builder.Navigation(value => value.Trades).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
