using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class AgentRunConfiguration : IEntityTypeConfiguration<AgentRun>
{
    public void Configure(EntityTypeBuilder<AgentRun> builder)
    {
        builder.ToTable("agent_runs", table =>
        {
            table.HasCheckConstraint("ck_agent_runs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts");
            table.HasCheckConstraint("ck_agent_runs_tokens", "(input_tokens IS NULL OR input_tokens >= 0) AND (output_tokens IS NULL OR output_tokens >= 0) AND (cached_input_tokens IS NULL OR cached_input_tokens >= 0) AND (reasoning_tokens IS NULL OR reasoning_tokens >= 0)");
        });
        builder.HasKey(run => run.Id);
        builder.Property(run => run.AgentType).HasConversion<string>().HasMaxLength(40);
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(run => run.Provider).HasMaxLength(40).IsRequired();
        builder.Property(run => run.Model).HasMaxLength(120);
        builder.Property(run => run.PromptVersion).HasMaxLength(80);
        builder.Property(run => run.OutputSchemaVersion).HasMaxLength(80);
        builder.Property(run => run.InputHash).HasMaxLength(128);
        builder.Property(run => run.AnalysisKey).HasMaxLength(64).IsRequired();
        builder.Property(run => run.LeaseOwner).HasMaxLength(200);
        builder.Property(run => run.ProviderResponseId).HasMaxLength(200);
        builder.Property(run => run.ProviderRequestId).HasMaxLength(200);
        builder.Property(run => run.ClientRequestId).HasMaxLength(200);
        builder.Property(run => run.ErrorCode).HasMaxLength(80);
        builder.Property(run => run.ErrorCategory).HasMaxLength(80);
        builder.Property(run => run.EstimatedCost).HasPrecision(18, 8);
        builder.Property(run => run.CostCurrency).HasMaxLength(3).IsRequired();
        builder.Property(run => run.PricingVersion).HasMaxLength(80);
        builder.Property(run => run.ErrorMessage).HasMaxLength(1000);
        builder.HasIndex(run => new { run.AgentType, run.CreatedAt });
        builder.HasIndex(run => run.RelatedEntityId);
        builder.HasIndex(run => run.WeeklyReviewAiAnalysisId).IsUnique();
        builder.HasIndex(run => run.IctMarketAiAnalysisId).IsUnique();
        builder.HasIndex(run => new { run.Status, run.NextAttemptAt });
        builder.HasIndex(run => run.LeaseExpiresAt);
        builder.HasIndex(run => run.AnalysisKey);
        builder.HasIndex(run => new { run.AgentType, run.Status });
        builder.HasIndex(run => run.CreatedAt);
    }
}
