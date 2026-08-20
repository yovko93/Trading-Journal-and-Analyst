using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewAiAnalysisConfiguration : IEntityTypeConfiguration<WeeklyReviewAiAnalysis>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewAiAnalysis> builder)
    {
        builder.ToTable("weekly_review_ai_analyses", table =>
        {
            table.HasCheckConstraint("ck_weekly_review_ai_analyses_generation", "generation > 0");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Provider).HasMaxLength(40).IsRequired();
        builder.Property(value => value.Model).HasMaxLength(120).IsRequired();
        builder.Property(value => value.PromptVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.PromptHash).HasMaxLength(64).IsRequired();
        builder.Property(value => value.OutputSchemaVersion).HasMaxLength(80).IsRequired();
        builder.Property(value => value.OutputSchemaHash).HasMaxLength(64).IsRequired();
        builder.Property(value => value.WeeklyReviewInputHash).HasMaxLength(64).IsRequired();
        builder.Property(value => value.AiInputHash).HasMaxLength(64).IsRequired();
        builder.Property(value => value.AnalysisKey).HasMaxLength(64).IsRequired();
        builder.Property(value => value.InputJson).HasColumnType("jsonb").IsRequired();
        builder.Property(value => value.OutputLanguage).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.ProviderResponseId).HasMaxLength(200);
        builder.Property(value => value.ProviderRequestId).HasMaxLength(200);
        builder.Property(value => value.ClientRequestId).HasMaxLength(200);
        builder.Property(value => value.OverallAssessment).HasMaxLength(40);
        builder.Property(value => value.ExecutiveSummary).HasMaxLength(4000);
        builder.Property(value => value.MainTheme).HasMaxLength(1000);
        builder.Property(value => value.StructuredOutputJson).HasColumnType("jsonb");
        builder.Property(value => value.ValidationSummaryJson).HasColumnType("jsonb");
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.Property(value => value.ErrorCode).HasMaxLength(80);
        builder.Property(value => value.ErrorCategory).HasMaxLength(80);
        builder.HasIndex(value => new { value.WeeklyReviewId, value.CreatedAt });
        builder.HasIndex(value => new { value.WeeklyReviewId, value.IsCurrent });
        builder.HasIndex(value => value.AgentRunId).IsUnique();
        builder.HasIndex(value => value.AiInputHash);
        builder.HasIndex(value => new { value.Status, value.CreatedAt });
        builder.HasIndex(value => new { value.AnalysisKey, value.Generation }).IsUnique();
        builder.HasIndex(value => new { value.WeeklyReviewId, value.AiInputHash, value.OutputLanguage })
            .IsUnique()
            .HasFilter("is_current = true");
        builder.HasOne(value => value.AgentRun)
            .WithOne(value => value.WeeklyReviewAiAnalysis)
            .HasForeignKey<WeeklyReviewAiAnalysis>(value => value.AgentRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
