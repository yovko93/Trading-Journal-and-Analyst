using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewTradeReferenceConfiguration
    : IEntityTypeConfiguration<WeeklyReviewTradeReference>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewTradeReference> builder)
    {
        builder.ToTable("weekly_review_trade_references");
        builder.HasKey(reference => new { reference.WeeklyReviewFindingId, reference.TradeId });
        builder.HasOne(reference => reference.Trade)
            .WithMany()
            .HasForeignKey(reference => reference.TradeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(reference => reference.TradeId);
    }
}
