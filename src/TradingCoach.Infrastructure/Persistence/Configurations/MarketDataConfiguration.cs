using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class FuturesProductConfiguration : IEntityTypeConfiguration<FuturesProduct>
{
    public void Configure(EntityTypeBuilder<FuturesProduct> builder)
    {
        builder.ToTable("futures_products", table =>
        {
            table.HasCheckConstraint("ck_futures_products_tick_size", "tick_size > 0");
            table.HasCheckConstraint("ck_futures_products_tick_value", "tick_value > 0");
            table.HasCheckConstraint("ck_futures_products_point_value", "point_value > 0");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.Name).HasMaxLength(160).IsRequired();
        builder.Property(value => value.Exchange).HasMaxLength(80).IsRequired();
        builder.Property(value => value.Currency).HasMaxLength(8).IsRequired();
        builder.Property(value => value.TickSize).HasPrecision(18, 9);
        builder.Property(value => value.TickValue).HasPrecision(18, 6);
        builder.Property(value => value.PointValue).HasPrecision(18, 6);
        builder.HasIndex(value => value.RootSymbol).IsUnique();
        builder.HasIndex(value => value.IsActive);
        builder.HasData(CanonicalFuturesProductCatalog.Products.Select(value => new
        {
            value.Id, value.RootSymbol, value.Name, value.Exchange, value.Currency,
            value.TickSize, value.TickValue, value.PointValue, IsActive = true,
            CreatedAt = CanonicalFuturesProductCatalog.SeededAt,
            UpdatedAt = CanonicalFuturesProductCatalog.SeededAt,
        }));
    }
}

internal sealed class FuturesContractConfiguration : IEntityTypeConfiguration<FuturesContract>
{
    public void Configure(EntityTypeBuilder<FuturesContract> builder)
    {
        builder.ToTable("futures_contracts"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Symbol).HasMaxLength(32).IsRequired();
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.ProviderSymbol).HasMaxLength(80).IsRequired();
        builder.Property(value => value.ExpirationMonthCode).HasMaxLength(1).IsRequired();
        builder.HasOne(value => value.FuturesProduct).WithMany(value => value.Contracts)
            .HasForeignKey(value => value.FuturesProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.FuturesProductId, value.Symbol }).IsUnique();
        builder.HasIndex(value => new { value.FuturesProductId, value.ExpirationAt });
        builder.HasIndex(value => new { value.Provider, value.ProviderInstrumentId });
        builder.HasIndex(value => new { value.IsActive, value.ExpirationAt });
    }
}

internal sealed class FuturesContractProviderIdentityConfiguration : IEntityTypeConfiguration<FuturesContractProviderIdentity>
{
    public void Configure(EntityTypeBuilder<FuturesContractProviderIdentity> builder)
    {
        builder.ToTable("futures_contract_provider_identities"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.ProviderSymbol).HasMaxLength(80).IsRequired();
        builder.HasOne(value => value.FuturesContract).WithMany(value => value.ProviderIdentities)
            .HasForeignKey(value => value.FuturesContractId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.FuturesContractId, value.Provider, value.EffectiveFrom }).IsUnique();
        builder.HasIndex(value => new { value.Provider, value.ProviderInstrumentId, value.EffectiveFrom });
    }
}

internal sealed class FuturesContractRollConfiguration : IEntityTypeConfiguration<FuturesContractRoll>
{
    public void Configure(EntityTypeBuilder<FuturesContractRoll> builder)
    {
        builder.ToTable("futures_contract_rolls"); builder.HasKey(value => value.Id);
        builder.Property(value => value.RollRule).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Source).HasMaxLength(80).IsRequired();
        builder.Property(value => value.Reason).HasMaxLength(1000);
        builder.HasOne(value => value.FuturesProduct).WithMany().HasForeignKey(value => value.FuturesProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.FromContract).WithMany().HasForeignKey(value => value.FromContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.ToContract).WithMany().HasForeignKey(value => value.ToContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.FuturesProductId, value.RollRule, value.EffectiveAt }).IsUnique();
    }
}

internal sealed class MarketBarConfiguration : IEntityTypeConfiguration<MarketBar>
{
    public void Configure(EntityTypeBuilder<MarketBar> builder)
    {
        builder.ToTable("market_bars", table =>
        {
            table.HasCheckConstraint("ck_market_bars_time", "close_time_utc > open_time_utc");
            table.HasCheckConstraint("ck_market_bars_volume", "volume >= 0");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Timeframe).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Open).HasPrecision(20, 9);
        builder.Property(value => value.High).HasPrecision(20, 9);
        builder.Property(value => value.Low).HasPrecision(20, 9);
        builder.Property(value => value.Close).HasPrecision(20, 9);
        builder.Property(value => value.Volume).HasPrecision(24, 6);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.ProviderDataset).HasMaxLength(80).IsRequired();
        builder.Property(value => value.QualityStatus).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(value => value.FuturesProduct).WithMany().HasForeignKey(value => value.FuturesProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.FuturesContract).WithMany().HasForeignKey(value => value.FuturesContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.SourceIngestionRun).WithMany().HasForeignKey(value => value.SourceIngestionRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.FuturesContractId, value.Timeframe, value.OpenTimeUtc }).IsUnique();
        builder.HasIndex(value => new { value.FuturesProductId, value.Timeframe, value.OpenTimeUtc });
        builder.HasIndex(value => new { value.QualityStatus, value.OpenTimeUtc });
    }
}

internal sealed class MarketBarRevisionConfiguration : IEntityTypeConfiguration<MarketBarRevision>
{
    public void Configure(EntityTypeBuilder<MarketBarRevision> builder)
    {
        builder.ToTable("market_bar_revisions"); builder.HasKey(value => value.Id);
        builder.Property(value => value.PreviousOpen).HasPrecision(20, 9);
        builder.Property(value => value.PreviousHigh).HasPrecision(20, 9);
        builder.Property(value => value.PreviousLow).HasPrecision(20, 9);
        builder.Property(value => value.PreviousClose).HasPrecision(20, 9);
        builder.Property(value => value.PreviousVolume).HasPrecision(24, 6);
        builder.Property(value => value.PreviousQualityStatus).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(value => value.MarketBar).WithMany().HasForeignKey(value => value.MarketBarId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.IngestionRun).WithMany().HasForeignKey(value => value.IngestionRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.MarketBarId, value.CreatedAt }).IsUnique();
    }
}

internal sealed class MarketDataIngestionRunConfiguration : IEntityTypeConfiguration<MarketDataIngestionRun>
{
    public void Configure(EntityTypeBuilder<MarketDataIngestionRun> builder)
    {
        builder.ToTable("market_data_ingestion_runs"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.RootSymbol).HasMaxLength(32).IsRequired();
        builder.Property(value => value.Timeframe).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.ProviderRequestId).HasMaxLength(160);
        builder.Property(value => value.ErrorCode).HasMaxLength(100);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasOne(value => value.FuturesContract).WithMany().HasForeignKey(value => value.FuturesContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.Status, value.CreatedAt });
        builder.HasIndex(value => new { value.RootSymbol, value.StartedAt });
    }
}

internal sealed class MarketDataGapConfiguration : IEntityTypeConfiguration<MarketDataGap>
{
    public void Configure(EntityTypeBuilder<MarketDataGap> builder)
    {
        builder.ToTable("market_data_gaps"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Timeframe).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(value => value.FuturesContract).WithMany().HasForeignKey(value => value.FuturesContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.FuturesContractId, value.Timeframe, value.FromUtc, value.ToUtc }).IsUnique();
        builder.HasIndex(value => new { value.Status, value.FuturesContractId });
    }
}

internal sealed class MarketCalendarOverrideConfiguration : IEntityTypeConfiguration<MarketCalendarOverride>
{
    public void Configure(EntityTypeBuilder<MarketCalendarOverride> builder)
    {
        builder.ToTable("market_calendar_overrides"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Product).HasMaxLength(12).IsRequired();
        builder.Property(value => value.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(value => value.TimeZoneId).HasMaxLength(120).IsRequired();
        builder.Property(value => value.Source).HasMaxLength(160).IsRequired();
        builder.HasIndex(value => new { value.Product, value.Date }).IsUnique();
    }
}

internal sealed class MarketDataJobConfiguration : IEntityTypeConfiguration<MarketDataJob>
{
    public void Configure(EntityTypeBuilder<MarketDataJob> builder)
    {
        builder.ToTable("market_data_jobs", table =>
            table.HasCheckConstraint("ck_market_data_jobs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.JobType).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(value => value.RequestJson).HasColumnType("jsonb").IsRequired();
        builder.Property(value => value.LeaseOwner).HasMaxLength(200);
        builder.Property(value => value.ErrorCode).HasMaxLength(100);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasIndex(value => new { value.Status, value.ScheduledFor });
        builder.HasIndex(value => value.LeaseExpiresAt);
        builder.HasIndex(value => new { value.RequestedByUserId, value.CreatedAt });
    }
}
