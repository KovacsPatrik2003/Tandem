using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tandem.Domain;

namespace Tandem.Infrastructure.Configurations;

internal sealed class IssueConfiguration : IEntityTypeConfiguration<Issue>
{
    public void Configure(EntityTypeBuilder<Issue> builder)
    {
        builder.Property(i => i.Title).HasMaxLength(Issue.TitleMaxLength);
        builder.Property(i => i.Description).HasMaxLength(Issue.DescriptionMaxLength);
        builder.Property(i => i.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Priority).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(i => new { i.ProjectId, i.Number }).IsUnique();
        builder.HasIndex(i => new { i.ProjectId, i.Status, i.Rank });
        // Board columns span all projects.
        builder.HasIndex(i => new { i.Status, i.Rank });

        builder.HasOne(i => i.Project).WithMany(p => p.Issues).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Assignee).WithMany().HasForeignKey(i => i.AssigneeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(i => i.Reporter).WithMany().HasForeignKey(i => i.ReporterId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(i => i.Labels).WithMany(l => l.Issues).UsingEntity("issue_labels");
    }
}

internal sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.Property(c => c.Body).HasMaxLength(Comment.BodyMaxLength);
        builder.HasOne(c => c.Issue).WithMany(i => i.Comments).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class IssueHistoryConfiguration : IEntityTypeConfiguration<IssueHistory>
{
    public void Configure(EntityTypeBuilder<IssueHistory> builder)
    {
        builder.ToTable("issue_history");
        builder.Property(h => h.Field).HasMaxLength(50);
        builder.HasIndex(h => new { h.IssueId, h.ChangedAt });
        builder.HasOne(h => h.Issue).WithMany(i => i.History).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(h => h.ChangedBy).WithMany().HasForeignKey(h => h.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}
