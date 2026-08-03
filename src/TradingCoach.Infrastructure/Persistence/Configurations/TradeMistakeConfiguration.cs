using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeMistakeConfiguration : IEntityTypeConfiguration<TradeMistake>
{
    public void Configure(EntityTypeBuilder<TradeMistake> builder)
    {
        builder.ToTable("trade_mistakes");
        builder.HasKey(value => new { value.TradeId, value.TradingMistakeId });
        builder.Property(value => value.Severity).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.Notes).HasMaxLength(1000);
        builder.HasIndex(value => value.TradingMistakeId);
        builder.HasOne(value => value.TradingMistake)
            .WithMany(value => value.TradeMistakes)
            .HasForeignKey(value => value.TradingMistakeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
