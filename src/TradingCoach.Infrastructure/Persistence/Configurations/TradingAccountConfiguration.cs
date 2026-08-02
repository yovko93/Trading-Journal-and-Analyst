using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class TradingAccountConfiguration : IEntityTypeConfiguration<TradingAccount>
{
    public void Configure(EntityTypeBuilder<TradingAccount> builder)
    {
        builder.ToTable("trading_accounts");
        builder.HasKey(account => account.Id);
        builder.Property(account => account.Name).HasMaxLength(120).IsRequired();
        builder.Property(account => account.Broker).HasMaxLength(120).IsRequired();
        builder.Property(account => account.ExternalAccountId).HasMaxLength(160);
        builder.Property(account => account.AccountType).HasConversion<string>().HasMaxLength(32);
        builder.Property(account => account.StartingBalance).HasPrecision(18, 2);
        builder.Property(account => account.Currency).HasMaxLength(3).IsRequired();
        builder.HasIndex(account => new { account.UserId, account.Name });
        builder.HasIndex(account => new { account.Broker, account.ExternalAccountId })
            .IsUnique()
            .HasFilter("external_account_id IS NOT NULL");

        builder.HasMany(account => account.Trades)
            .WithOne(trade => trade.TradingAccount)
            .HasForeignKey(trade => trade.TradingAccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(account => account.ImportBatches)
            .WithOne(batch => batch.TradingAccount)
            .HasForeignKey(batch => batch.TradingAccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(account => account.WeeklyReviews)
            .WithOne(review => review.TradingAccount)
            .HasForeignKey(review => review.TradingAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(account => account.Trades).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(account => account.ImportBatches).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(account => account.ImportedExecutions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(account => account.WeeklyReviews).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
