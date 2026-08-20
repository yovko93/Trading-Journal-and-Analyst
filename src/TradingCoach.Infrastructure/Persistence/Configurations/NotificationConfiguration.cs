using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.ToTable("user_notifications");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Type).HasConversion<string>().HasMaxLength(48);
        builder.Property(value => value.Severity).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.Title).HasMaxLength(200).IsRequired();
        builder.Property(value => value.Message).HasMaxLength(1000).IsRequired();
        builder.Property(value => value.ActionUrl).HasMaxLength(500);
        builder.HasIndex(value => new { value.UserId, value.CreatedAt });
        builder.HasIndex(value => new { value.UserId, value.IsRead, value.CreatedAt });
        builder.HasIndex(value => new { value.UserId, value.Type, value.RelatedAutomationRunId })
            .IsUnique().HasFilter("related_automation_run_id IS NOT NULL");
        builder.HasOne<WeeklyReview>().WithMany().HasForeignKey(value => value.RelatedWeeklyReviewId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WeeklyReviewAiAnalysis>().WithMany().HasForeignKey(value => value.RelatedWeeklyAiAnalysisId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WeeklyAutomationRun>().WithMany().HasForeignKey(value => value.RelatedAutomationRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("notification_deliveries", table =>
            table.HasCheckConstraint("ck_notification_deliveries_attempts", "attempt_count >= 0 AND max_attempts > 0 AND attempt_count <= max_attempts"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(value => value.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(value => value.ProviderMessageId).HasMaxLength(200);
        builder.Property(value => value.ErrorCode).HasMaxLength(80);
        builder.Property(value => value.SafeFailureReason).HasMaxLength(1000);
        builder.HasOne(value => value.UserNotification).WithMany(value => value.Deliveries)
            .HasForeignKey(value => value.UserNotificationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(value => new { value.Status, value.NextAttemptAt });
        builder.HasIndex(value => new { value.UserNotificationId, value.Channel }).IsUnique();
    }
}
