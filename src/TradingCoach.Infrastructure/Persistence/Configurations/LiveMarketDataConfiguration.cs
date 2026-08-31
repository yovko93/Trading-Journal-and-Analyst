using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class LiveMarketDataCursorConfiguration : IEntityTypeConfiguration<LiveMarketDataCursor>
{
    public void Configure(EntityTypeBuilder<LiveMarketDataCursor> builder)
    {
        builder.ToTable("live_market_data_cursors", table =>
        {
            table.HasCheckConstraint("ck_live_market_data_cursors_ts", "last_ts_event_ns >= 0");
            table.HasCheckConstraint("ck_live_market_data_cursors_ordinal", "records_seen_at_last_ts_event >= 0");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Dataset).HasMaxLength(80).IsRequired();
        builder.Property(value => value.Schema).HasMaxLength(40).IsRequired();
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.HasIndex(value => new
        {
            value.Provider, value.Dataset, value.Schema, value.ProviderInstrumentId,
        }).IsUnique();
        builder.HasIndex(value => new { value.RootSymbol, value.UpdatedAt });
    }
}

internal sealed class LiveMarketDataSessionConfiguration : IEntityTypeConfiguration<LiveMarketDataSession>
{
    public void Configure(EntityTypeBuilder<LiveMarketDataSession> builder)
    {
        builder.ToTable("live_market_data_sessions");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Dataset).HasMaxLength(80).IsRequired();
        builder.Property(value => value.ProviderSessionId).HasMaxLength(160);
        builder.Property(value => value.State).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.DisconnectReason).HasMaxLength(300);
        builder.Property(value => value.ErrorCode).HasMaxLength(100);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasIndex(value => value.StartedAt);
        builder.HasIndex(value => new { value.State, value.LastRecordReceivedAt });
    }
}

internal sealed class LiveMarketDataLeaseConfiguration : IEntityTypeConfiguration<LiveMarketDataLease>
{
    public void Configure(EntityTypeBuilder<LiveMarketDataLease> builder)
    {
        builder.ToTable("live_market_data_leases");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.LeaseName).HasMaxLength(120).IsRequired();
        builder.Property(value => value.OwnerInstanceId).HasMaxLength(200);
        builder.HasIndex(value => value.LeaseName).IsUnique();
        builder.HasIndex(value => value.ExpiresAt);
    }
}

internal sealed class LiveMarketDataDiagnosticSnapshotConfiguration
    : IEntityTypeConfiguration<LiveMarketDataDiagnosticSnapshot>
{
    public void Configure(EntityTypeBuilder<LiveMarketDataDiagnosticSnapshot> builder)
    {
        builder.ToTable("live_market_data_diagnostic_snapshots");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.ContractSymbol).HasMaxLength(32);
        builder.Property(value => value.ConnectionState).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.FreshnessStatus).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.FreshnessReason).HasMaxLength(100).IsRequired();
        builder.Property(value => value.EventToLocalP50Ms).HasPrecision(18, 6);
        builder.Property(value => value.EventToLocalP95Ms).HasPrecision(18, 6);
        builder.Property(value => value.EventToLocalP99Ms).HasPrecision(18, 6);
        builder.Property(value => value.GatewayToLocalP50Ms).HasPrecision(18, 6);
        builder.Property(value => value.GatewayToLocalP95Ms).HasPrecision(18, 6);
        builder.Property(value => value.GatewayToLocalP99Ms).HasPrecision(18, 6);
        builder.Property(value => value.RecordsPerSecond).HasPrecision(18, 6);
        builder.Property(value => value.WarningsJson).HasColumnType("jsonb").IsRequired();
        builder.HasOne(value => value.Session).WithMany().HasForeignKey(value => value.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.RootSymbol, value.CapturedAt });
        builder.HasIndex(value => new { value.SessionId, value.CapturedAt });
    }
}
