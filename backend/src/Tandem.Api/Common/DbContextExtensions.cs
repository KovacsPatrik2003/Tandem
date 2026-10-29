using Microsoft.EntityFrameworkCore;
using Tandem.Domain;
using Tandem.Infrastructure;

namespace Tandem.Api.Common;

public static class DbContextExtensions
{
    public static Task<Project?> FindProjectAsync(this TandemDbContext db, string key, CancellationToken ct) =>
        db.Projects.SingleOrDefaultAsync(p => p.Key == key.ToUpperInvariant(), ct);
}
