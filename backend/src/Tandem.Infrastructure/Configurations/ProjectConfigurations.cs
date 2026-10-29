using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tandem.Domain;

namespace Tandem.Infrastructure.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.Property(p => p.Key).HasMaxLength(Project.KeyMaxLength);
        builder.Property(p => p.Name).HasMaxLength(Project.NameMaxLength);
        builder.HasIndex(p => p.Key).IsUnique();
    }
}

internal sealed class LabelConfiguration : IEntityTypeConfiguration<Label>
{
    public void Configure(EntityTypeBuilder<Label> builder)
    {
        builder.Property(l => l.Name).HasMaxLength(Label.NameMaxLength);
        builder.Property(l => l.Color).HasMaxLength(7);
        builder.HasIndex(l => new { l.ProjectId, l.Name }).IsUnique();
        builder.HasOne(l => l.Project).WithMany(p => p.Labels).OnDelete(DeleteBehavior.Cascade);
    }
}
