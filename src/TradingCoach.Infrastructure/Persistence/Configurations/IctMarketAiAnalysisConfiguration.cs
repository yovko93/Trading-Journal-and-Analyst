using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class IctMarketAiAnalysisConfiguration : IEntityTypeConfiguration<IctMarketAiAnalysis>
{
    public void Configure(EntityTypeBuilder<IctMarketAiAnalysis> builder)
    {
        builder.ToTable("ict_market_ai_analyses", table =>
            table.HasCheckConstraint("ck_ict_market_ai_analyses_generation", "generation > 0"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.IctConfigurationVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.MarketDataInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.IctAnalysisInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.AiInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.AnalysisKey).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Model).HasMaxLength(120).IsRequired();
        builder.Property(value => value.PromptVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.PromptHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.OutputSchemaVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.OutputSchemaHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.OutputLanguage).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.InputJson).HasColumnType("jsonb").IsRequired();
        builder.Property(value => value.StructuredOutputJson).HasColumnType("jsonb");
        builder.Property(value => value.ValidationSummaryJson).HasColumnType("jsonb");
        builder.Property(value => value.ProviderResponseId).HasMaxLength(200);
        builder.Property(value => value.ProviderRequestId).HasMaxLength(200);
        builder.Property(value => value.ClientRequestId).HasMaxLength(200);
        builder.Property(value => value.NqDecision).HasMaxLength(40);
        builder.Property(value => value.EsDecision).HasMaxLength(40);
        builder.Property(value => value.YmDecision).HasMaxLength(40);
        builder.Property(value => value.StaleReason).HasMaxLength(1000);
        builder.Property(value => value.ErrorCode).HasMaxLength(100);
        builder.Property(value => value.ErrorCategory).HasMaxLength(80);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasIndex(value => new { value.UserId, value.AsOfUtc });
        builder.HasIndex(value => new { value.Status, value.CreatedAt });
        builder.HasIndex(value => value.AiInputHash);
        builder.HasIndex(value => value.AnalysisKey);
        builder.HasIndex(value => new { value.IsCurrent, value.AsOfUtc });
        builder.HasIndex(value => value.AgentRunId).IsUnique();
        builder.HasIndex(value => new { value.AnalysisKey, value.Generation }).IsUnique();
        builder.HasOne(value => value.AgentRun).WithOne(value => value.IctMarketAiAnalysis)
            .HasForeignKey<IctMarketAiAnalysis>(value => value.AgentRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class IctMarketAiAnalysisIctRunConfiguration
    : IEntityTypeConfiguration<IctMarketAiAnalysisIctRun>
{
    public void Configure(EntityTypeBuilder<IctMarketAiAnalysisIctRun> builder)
    {
        builder.ToTable("ict_market_ai_analysis_ict_runs");
        builder.HasKey(value => new { value.IctMarketAiAnalysisId, value.IctAnalysisRunId });
        builder.Property(value => value.RootSymbol).HasMaxLength(12).IsRequired();
        builder.Property(value => value.MarketDataInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(value => value.IctAnalysisInputHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasOne(value => value.IctMarketAiAnalysis).WithMany(value => value.Sources)
            .HasForeignKey(value => value.IctMarketAiAnalysisId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.IctAnalysisRun).WithMany()
            .HasForeignKey(value => value.IctAnalysisRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => value.IctAnalysisRunId);
        builder.HasIndex(value => new { value.IctMarketAiAnalysisId, value.RootSymbol }).IsUnique();
    }
}
