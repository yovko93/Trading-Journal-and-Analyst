using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class IctAnalysisRunConfiguration : IEntityTypeConfiguration<IctAnalysisRun>
{
    public void Configure(EntityTypeBuilder<IctAnalysisRun> builder)
    {
        builder.ToTable("ict_analysis_runs", table =>
        {
            table.HasCheckConstraint("ck_ict_analysis_runs_period", "to_utc > from_utc");
            table.HasCheckConstraint("ck_ict_analysis_runs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
            table.HasCheckConstraint("ck_ict_analysis_runs_counts", "feature_count >= 0 AND warning_count >= 0 AND processed_bar_count >= 0 AND total_bar_count >= 0");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.BaseTimeframe).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.ConfigurationVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.MarketDataInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.AnalysisInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.LeaseOwner).HasMaxLength(200);
        builder.Property(value => value.ErrorCode).HasMaxLength(100);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.Property(value => value.StaleReason).HasMaxLength(1000);
        builder.HasOne(value => value.FuturesContract).WithMany().HasForeignKey(value => value.FuturesContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.RootSymbol, value.FromUtc, value.ToUtc });
        builder.HasIndex(value => new { value.Status, value.CreatedAt });
        builder.HasIndex(value => value.AnalysisInputHash);
        builder.HasIndex(value => value.LeaseExpiresAt);
    }
}

internal sealed class IctFeatureConfiguration : IEntityTypeConfiguration<IctFeature>
{
    public void Configure(EntityTypeBuilder<IctFeature> builder)
    {
        builder.ToTable("ict_features", table => table.HasCheckConstraint("ck_ict_features_price_bounds",
            "price_low IS NULL OR price_high IS NULL OR price_low <= price_high"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.ContractSymbol).HasMaxLength(32).IsRequired();
        builder.Property(value => value.FeatureType).HasConversion<string>().HasMaxLength(48);
        builder.Property(value => value.Timeframe).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Direction).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.Price).HasPrecision(20, 9);
        builder.Property(value => value.PriceLow).HasPrecision(20, 9);
        builder.Property(value => value.PriceHigh).HasPrecision(20, 9);
        builder.Property(value => value.Strength).HasPrecision(20, 9);
        builder.Property(value => value.State).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.AlgorithmCode).HasMaxLength(80).IsRequired();
        builder.Property(value => value.AlgorithmVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.EvidenceJson).HasColumnType("jsonb").IsRequired();
        builder.HasOne(value => value.IctAnalysisRun).WithMany(value => value.Features)
            .HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.FeatureType, value.DetectedAtUtc });
        builder.HasIndex(value => new { value.RootSymbol, value.FeatureType, value.DetectedAtUtc });
        builder.HasIndex(value => new { value.State, value.FeatureType });
    }
}

internal sealed class IctFeatureBarReferenceConfiguration : IEntityTypeConfiguration<IctFeatureBarReference>
{
    public void Configure(EntityTypeBuilder<IctFeatureBarReference> builder)
    {
        builder.ToTable("ict_feature_bar_references");
        builder.HasKey(value => new { value.IctFeatureId, value.MarketBarId, value.Role });
        builder.Property(value => value.Role).HasConversion<string>().HasMaxLength(24);
        builder.HasOne(value => value.IctFeature).WithMany(value => value.BarReferences)
            .HasForeignKey(value => value.IctFeatureId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.MarketBar).WithMany().HasForeignKey(value => value.MarketBarId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => value.MarketBarId);
    }
}

internal sealed class IctFeatureSourceReferenceConfiguration : IEntityTypeConfiguration<IctFeatureSourceReference>
{
    public void Configure(EntityTypeBuilder<IctFeatureSourceReference> builder)
    {
        builder.ToTable("ict_feature_source_references");
        builder.HasKey(value => new { value.IctFeatureId, value.SourceFeatureId, value.Role });
        builder.Property(value => value.Role).HasMaxLength(80).IsRequired();
        builder.HasOne(value => value.IctFeature).WithMany(value => value.SourceReferences)
            .HasForeignKey(value => value.IctFeatureId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.SourceFeature).WithMany().HasForeignKey(value => value.SourceFeatureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => value.SourceFeatureId);
    }
}

internal sealed class LiquidityPoolConfiguration : IEntityTypeConfiguration<LiquidityPool>
{
    public void Configure(EntityTypeBuilder<LiquidityPool> builder)
    {
        builder.ToTable("ict_liquidity_pools", table => table.HasCheckConstraint("ck_ict_liquidity_pools_touch_count", "touch_count > 0"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.ExpectedSweepDirection).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.Price).HasPrecision(20, 9);
        builder.HasOne(value => value.IctAnalysisRun).WithMany().HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.SourceFeature).WithMany().HasForeignKey(value => value.SourceFeatureId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.RootSymbol, value.IsActive, value.Price });
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.Type, value.FormedAtUtc });
    }
}

internal sealed class IctSessionRangeConfiguration : IEntityTypeConfiguration<IctSessionRange>
{
    public void Configure(EntityTypeBuilder<IctSessionRange> builder)
    {
        builder.ToTable("ict_session_ranges", table => table.HasCheckConstraint("ck_ict_session_ranges_values", "end_utc > start_utc AND low <= high"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.SessionCode).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Open).HasPrecision(20, 9); builder.Property(value => value.High).HasPrecision(20, 9);
        builder.Property(value => value.Low).HasPrecision(20, 9); builder.Property(value => value.Close).HasPrecision(20, 9);
        builder.HasOne(value => value.IctAnalysisRun).WithMany().HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.RootSymbol, value.SessionCode, value.TradingDate }).IsUnique();
    }
}

internal sealed class IctAnalysisWarningConfiguration : IEntityTypeConfiguration<IctAnalysisWarning>
{
    public void Configure(EntityTypeBuilder<IctAnalysisWarning> builder)
    {
        builder.ToTable("ict_analysis_warnings"); builder.HasKey(value => value.Id);
        builder.Property(value => value.Code).HasConversion<string>().HasMaxLength(48);
        builder.Property(value => value.Message).HasMaxLength(1000).IsRequired();
        builder.HasOne(value => value.IctAnalysisRun).WithMany(value => value.Warnings)
            .HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.Code });
    }
}

internal sealed class IctScenarioConfiguration : IEntityTypeConfiguration<IctScenario>
{
    public void Configure(EntityTypeBuilder<IctScenario> builder)
    {
        builder.ToTable("ict_scenarios", table => table.HasCheckConstraint("ck_ict_scenarios_entry_zone",
            "entry_zone_low IS NULL OR entry_zone_high IS NULL OR entry_zone_low <= entry_zone_high"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.Direction).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.EntryZoneLow).HasPrecision(20, 9); builder.Property(value => value.EntryZoneHigh).HasPrecision(20, 9);
        builder.Property(value => value.InvalidationPrice).HasPrecision(20, 9);
        builder.Property(value => value.State).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.RuleSetVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.ModelCode).HasMaxLength(80).IsRequired();
        builder.Property(value => value.InvalidationRuleCode).HasMaxLength(100).IsRequired();
        builder.Property(value => value.SessionCode).HasMaxLength(40);
        builder.HasOne(value => value.IctAnalysisRun).WithMany(value => value.Scenarios)
            .HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.RootSymbol, value.EvaluatedAtUtc });
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.State });
        builder.HasIndex(value => new { value.IctAnalysisRunId, value.Score });
        builder.HasIndex(value => new { value.ModelCode, value.Direction, value.Score });
        builder.HasIndex(value => new { value.SessionCode, value.HtfAligned, value.SmtPresent, value.FvgPresent });
    }
}

internal sealed class IctScenarioFactorConfiguration : IEntityTypeConfiguration<IctScenarioFactor>
{
    public void Configure(EntityTypeBuilder<IctScenarioFactor> builder)
    {
        builder.ToTable("ict_scenario_factors"); builder.HasKey(value => value.Id);
        builder.Property(value => value.RuleCode).HasMaxLength(100).IsRequired();
        builder.Property(value => value.EvidenceJson).HasColumnType("jsonb").IsRequired();
        builder.HasOne(value => value.IctScenario).WithMany(value => value.Factors)
            .HasForeignKey(value => value.IctScenarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.IctScenarioId, value.RuleCode }).IsUnique();
    }
}

internal sealed class IctScenarioObjectiveConfiguration : IEntityTypeConfiguration<IctScenarioObjective>
{
    public void Configure(EntityTypeBuilder<IctScenarioObjective> builder)
    {
        builder.ToTable("ict_scenario_objectives"); builder.HasKey(value => new { value.IctScenarioId, value.Sequence });
        builder.Property(value => value.Price).HasPrecision(20, 9);
        builder.HasOne(value => value.IctScenario).WithMany(value => value.Objectives)
            .HasForeignKey(value => value.IctScenarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.SourceFeature).WithMany().HasForeignKey(value => value.SourceFeatureId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class IctScenarioFeatureReferenceConfiguration : IEntityTypeConfiguration<IctScenarioFeatureReference>
{
    public void Configure(EntityTypeBuilder<IctScenarioFeatureReference> builder)
    {
        builder.ToTable("ict_scenario_feature_references");
        builder.HasKey(value => new { value.IctScenarioId, value.IctFeatureId, value.Role });
        builder.Property(value => value.Role).HasMaxLength(100).IsRequired();
        builder.HasOne(value => value.IctScenario).WithMany(value => value.FeatureReferences)
            .HasForeignKey(value => value.IctScenarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.IctFeature).WithMany(value => value.ScenarioReferences)
            .HasForeignKey(value => value.IctFeatureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => value.IctFeatureId);
    }
}

internal sealed class IctScenarioOutcomeConfiguration : IEntityTypeConfiguration<IctScenarioOutcome>
{
    public void Configure(EntityTypeBuilder<IctScenarioOutcome> builder)
    {
        builder.ToTable("ict_scenario_outcomes"); builder.HasKey(value => value.IctScenarioId);
        builder.Property(value => value.MaximumFavorableExcursion).HasPrecision(20, 9);
        builder.Property(value => value.MaximumAdverseExcursion).HasPrecision(20, 9);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(24);
        builder.HasOne(value => value.IctScenario).WithOne(value => value.Outcome)
            .HasForeignKey<IctScenarioOutcome>(value => value.IctScenarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => value.Status);
    }
}
