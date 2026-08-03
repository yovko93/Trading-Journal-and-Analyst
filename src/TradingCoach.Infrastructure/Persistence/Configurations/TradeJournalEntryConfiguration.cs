using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradeJournalEntryConfiguration : IEntityTypeConfiguration<TradeJournalEntry>
{
    public void Configure(EntityTypeBuilder<TradeJournalEntry> builder)
    {
        builder.ToTable(
            "trade_journal_entries",
            table =>
            {
                table.HasCheckConstraint(
                    "ck_trade_journal_entries_confidence_score",
                    "confidence_score IS NULL OR confidence_score BETWEEN 1 AND 10");
                table.HasCheckConstraint(
                    "ck_trade_journal_entries_discipline_score",
                    "discipline_score IS NULL OR discipline_score BETWEEN 1 AND 10");
            });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.EntryType).HasConversion<string>().HasMaxLength(24);
        builder.Property(entry => entry.Emotion).HasConversion<string>().HasMaxLength(24);
        builder.Property(entry => entry.Content).HasMaxLength(8000).IsRequired();
        builder.HasIndex(entry => new { entry.TradeId, entry.CreatedAt });
        builder.HasIndex(entry => new { entry.TradeId, entry.IsDeleted });
    }
}
