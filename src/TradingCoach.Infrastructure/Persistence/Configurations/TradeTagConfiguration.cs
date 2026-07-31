using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeTagConfiguration : IEntityTypeConfiguration<TradeTag>
{
    public void Configure(EntityTypeBuilder<TradeTag> builder)
    {
        builder.ToTable("trade_tags");
        builder.HasKey(tradeTag => new { tradeTag.TradeId, tradeTag.TagId });
        builder.HasIndex(tradeTag => tradeTag.TagId);
    }
}
