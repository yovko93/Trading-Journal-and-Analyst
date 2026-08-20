using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class WeeklyReviewFindingConfiguration : IEntityTypeConfiguration<WeeklyReviewFinding>
{
    public void Configure(EntityTypeBuilder<WeeklyReviewFinding> builder)
    {
        builder.ToTable("weekly_review_findings");
        builder.HasKey(finding => finding.Id);
        builder.Property(finding => finding.FindingType).HasConversion<string>().HasMaxLength(32);
        builder.Property(finding => finding.Severity).HasConversion<string>().HasMaxLength(24);
        builder.Property(finding => finding.Source).HasConversion<string>().HasMaxLength(24);
        builder.Property(finding => finding.Title).HasMaxLength(200).IsRequired();
        builder.Property(finding => finding.Description).HasMaxLength(8000).IsRequired();
        builder.Property(finding => finding.Recommendation).HasMaxLength(4000);
        builder.HasIndex(finding => new { finding.WeeklyReviewId, finding.Severity });
        builder.HasIndex(finding => new { finding.WeeklyReviewId, finding.Source });
        builder.HasIndex(finding => finding.WeeklyReviewAiAnalysisId);
        builder.HasOne(finding => finding.WeeklyReviewAiAnalysis)
            .WithMany()
            .HasForeignKey(finding => finding.WeeklyReviewAiAnalysisId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(finding => finding.TradeReferences)
            .WithOne(reference => reference.WeeklyReviewFinding)
            .HasForeignKey(reference => reference.WeeklyReviewFindingId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(finding => finding.TradeReferences).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
