using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tags");
        builder.HasKey(tag => tag.Id);
        builder.Property(tag => tag.Name).HasMaxLength(80).IsRequired();
        builder.Property(tag => tag.NormalizedName).HasMaxLength(80).IsRequired();
        builder.Property(tag => tag.Description).HasMaxLength(500);
        builder.Property(tag => tag.IsActive).HasDefaultValue(true);
        builder.Property(tag => tag.UpdatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(tag => new { tag.UserId, tag.NormalizedName }).IsUnique();
        builder.HasIndex(tag => new { tag.UserId, tag.IsArchived });
        builder.HasMany(tag => tag.TradeTags)
            .WithOne(tradeTag => tradeTag.Tag)
            .HasForeignKey(tradeTag => tradeTag.TagId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(tag => tag.TradeTags).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
