using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Tandem.Domain;
using Tandem.Infrastructure.Seeding;

namespace Tandem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = BuildConnectionString(configuration);

        services.AddDbContext<TandemDbContext>(options => options.UseTandemNpgsql(connectionString));

        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<TandemDbContext>()
            .AddSignInManager();

        // Persist keys in the database so auth cookies survive container restarts.
        services.AddDataProtection()
            .SetApplicationName("Tandem")
            .PersistKeysToDbContext<TandemDbContext>();

        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<DatabaseInitializer>();

        return services;
    }

    /// <summary>
    /// <c>ConnectionStrings:Default</c>, with <c>Database:Password</c> (e.g. a Docker secret file) as the password
    /// when it is set, so the password never has to travel inside the connection string.
    /// </summary>
    public static string BuildConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:Default' is not configured.");

        var password = configuration["Database:Password"];
        if (string.IsNullOrEmpty(password))
            return connectionString;

        return new NpgsqlConnectionStringBuilder(connectionString) { Password = password }.ConnectionString;
    }

    internal static DbContextOptionsBuilder UseTandemNpgsql(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
