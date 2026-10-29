using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Tandem.Domain;

namespace Tandem.Infrastructure;

public class TandemDbContext(DbContextOptions<TandemDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Issue> Issues => Set<Issue>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<IssueHistory> IssueHistory => Set<IssueHistory>();

    /// <summary>
    /// Atomically takes the next issue number of a project. The row lock taken by the UPDATE is held until
    /// the surrounding transaction ends, so concurrent creators are serialized and a rollback frees the number.
    /// Must be called inside a transaction that also inserts the issue.
    /// </summary>
    public async Task<int> AllocateIssueNumberAsync(int projectId, CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("Issue numbers must be allocated inside a transaction.");

        // UPDATE ... RETURNING is not composable, so materialize before taking the single row.
        var numbers = await Database
            .SqlQuery<int>($"""
                UPDATE projects SET next_issue_number = next_issue_number + 1
                WHERE id = {projectId}
                RETURNING next_issue_number - 1 AS "Value"
                """)
            .ToListAsync(ct);
        return numbers.Single();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(TandemDbContext).Assembly);
    }
}
