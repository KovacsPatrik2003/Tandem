using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Tandem.Infrastructure;

/// <summary>Used by `dotnet ef` only; the connection is never opened when adding migrations.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TandemDbContext>
{
    public TandemDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=tandem;Username=tandem;Password=tandem";

        var builder = new DbContextOptionsBuilder<TandemDbContext>();
        builder.UseTandemNpgsql(connectionString);
        return new TandemDbContext(builder.Options);
    }
}
