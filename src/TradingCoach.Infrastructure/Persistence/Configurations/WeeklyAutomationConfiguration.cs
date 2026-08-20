using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewAutomationSettingsConfiguration : IEntityTypeConfiguration<WeeklyReviewAutomationSettings>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewAutomationSettings> builder)
    {
        builder.ToTable("weekly_review_automation_settings", table =>
        {
            table.HasCheckConstraint("ck_weekly_automation_budget", "monthly_ai_budget_usd IS NULL OR monthly_ai_budget_usd > 0");
            table.HasCheckConstraint("ck_weekly_automation_daily_limit", "max_automatic_ai_analyses_per_day BETWEEN 1 AND 20");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.TimeZoneId).HasMaxLength(120).IsRequired();
        builder.Property(value => value.RunDay).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.AiOutputLanguage).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.MonthlyAiBudgetUsd).HasPrecision(18, 2);
        builder.HasIndex(value => value.UserId).IsUnique();
        builder.HasIndex(value => value.IsEnabled);
    }
}

internal sealed class WeeklyReviewAutomationAccountConfiguration : IEntityTypeConfiguration<WeeklyReviewAutomationAccount>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewAutomationAccount> builder)
    {
        builder.ToTable("weekly_review_automation_accounts");
        builder.HasKey(value => new { value.AutomationSettingsId, value.TradingAccountId });
        builder.HasOne(value => value.AutomationSettings).WithMany(value => value.Accounts)
            .HasForeignKey(value => value.AutomationSettingsId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.TradingAccount).WithMany()
            .HasForeignKey(value => value.TradingAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.AutomationSettingsId, value.IsEnabled });
    }
}

internal sealed class WeeklyAutomationRunConfiguration : IEntityTypeConfiguration<WeeklyAutomationRun>
{
    public void Configure(EntityTypeBuilder<WeeklyAutomationRun> builder)
    {
        builder.ToTable("weekly_automation_runs");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.TimeZoneId).HasMaxLength(120).IsRequired();
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(value => value.ErrorCode).HasMaxLength(80);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasOne(value => value.TradingAccount).WithMany()
            .HasForeignKey(value => value.TradingAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.WeeklyReview).WithMany()
            .HasForeignKey(value => value.WeeklyReviewId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(value => value.WeeklyReviewAiAnalysis).WithMany()
            .HasForeignKey(value => value.WeeklyReviewAiAnalysisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(value => new { value.UserId, value.ScheduledFor });
        builder.HasIndex(value => new { value.TradingAccountId, value.WeekStartDate }).IsUnique();
        builder.HasIndex(value => new { value.Status, value.ScheduledFor });
        builder.HasIndex(value => value.WeeklyReviewAiAnalysisId).IsUnique();
    }
}

internal sealed class ScheduledJobConfiguration : IEntityTypeConfiguration<ScheduledJob>
{
    public void Configure(EntityTypeBuilder<ScheduledJob> builder)
    {
        builder.ToTable("scheduled_jobs", table =>
            table.HasCheckConstraint("ck_scheduled_jobs_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.JobType).HasConversion<string>().HasMaxLength(40);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.ScheduleKey).HasMaxLength(64).IsRequired();
        builder.Property(value => value.LeaseOwner).HasMaxLength(200);
        builder.Property(value => value.ErrorCode).HasMaxLength(80);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.Property(value => value.PayloadJson).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(value => value.ScheduleKey).IsUnique();
        builder.HasIndex(value => new { value.Status, value.ScheduledFor });
        builder.HasIndex(value => new { value.Status, value.NextAttemptAt });
        builder.HasIndex(value => value.LeaseExpiresAt);
    }
}
