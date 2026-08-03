using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradingMistakeConfiguration : IEntityTypeConfiguration<TradingMistake>
{
    public void Configure(EntityTypeBuilder<TradingMistake> builder)
    {
        builder.ToTable("trading_mistakes");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Name).HasMaxLength(120).IsRequired();
        builder.Property(value => value.NormalizedName).HasMaxLength(120).IsRequired();
        builder.Property(value => value.Description).HasMaxLength(1000);
        builder.Property(value => value.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.DefaultSeverity).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(value => new { value.UserId, value.NormalizedName }).IsUnique();
        builder.HasIndex(value => new { value.UserId, value.Category });
        builder.HasIndex(value => new { value.UserId, value.IsArchived });
        builder.Navigation(value => value.TradeMistakes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
