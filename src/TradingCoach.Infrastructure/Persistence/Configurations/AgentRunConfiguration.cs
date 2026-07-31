using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Persistence.Configurations;

internal sealed class AgentRunConfiguration : IEntityTypeConfiguration<AgentRun>
{
    public void Configure(EntityTypeBuilder<AgentRun> builder)
    {
        builder.ToTable("agent_runs");
        builder.HasKey(run => run.Id);
        builder.Property(run => run.AgentType).HasConversion<string>().HasMaxLength(40);
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(run => run.Model).HasMaxLength(120);
        builder.Property(run => run.PromptVersion).HasMaxLength(80);
        builder.Property(run => run.InputHash).HasMaxLength(128);
        builder.Property(run => run.EstimatedCost).HasPrecision(18, 6);
        builder.Property(run => run.ErrorMessage).HasMaxLength(8000);
        builder.HasIndex(run => new { run.AgentType, run.CreatedAt });
        builder.HasIndex(run => run.RelatedEntityId);
    }
}
