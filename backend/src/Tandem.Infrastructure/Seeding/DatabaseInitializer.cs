using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Tandem.Domain;

namespace Tandem.Infrastructure.Seeding;

public sealed class DatabaseInitializer(
    TandemDbContext db,
    UserManager<User> userManager,
    IDataProtectionProvider dataProtection,
    IOptions<SeedOptions> seedOptions,
    ILogger<DatabaseInitializer> logger)
{
    // Arbitrary constant shared by every API replica: only one of them initializes at a time.
    private const long InitializationLockKey = 0x54414E44454D; // "TANDEM"
    private static readonly TimeSpan DatabaseWaitLimit = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Waits for the database, then migrates, seeds users and creates the data protection key while holding a
    /// PostgreSQL advisory lock, so replicas starting together never race (e.g. two keys, duplicate users).
    /// </summary>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        // The lock lives on its own unpooled connection: closing it always releases the lock.
        var lockConnectionString = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString())
        {
            Pooling = false,
        }.ConnectionString;

        await using var lockConnection = await OpenWhenAvailableAsync(lockConnectionString, ct);
        await ExecuteAsync(lockConnection, "SELECT pg_advisory_lock(@key)", ct);
        try
        {
            await MigrateAsync(ct);
            await SeedUsersAsync();
            // Creates the first key ring entry if none exists yet; later replicas just load it.
            dataProtection.CreateProtector("Tandem.Startup").Protect("warm-up");
        }
        finally
        {
            await ExecuteAsync(lockConnection, "SELECT pg_advisory_unlock(@key)", CancellationToken.None);
        }
    }

    private async Task MigrateAsync(CancellationToken ct)
    {
        logger.LogInformation("Applying database migrations");
        await db.Database.MigrateAsync(ct);
    }

    /// <summary>Creates the configured users if they do not exist yet. Existing users are never modified.</summary>
    private async Task SeedUsersAsync()
    {
        foreach (var seed in seedOptions.Value.Users.Where(u => !string.IsNullOrWhiteSpace(u.Email)))
        {
            if (await userManager.FindByEmailAsync(seed.Email) is not null)
                continue;

            var user = new User
            {
                UserName = seed.Email,
                Email = seed.Email,
                EmailConfirmed = true,
                DisplayName = string.IsNullOrWhiteSpace(seed.DisplayName) ? seed.Email : seed.DisplayName,
            };

            var result = await userManager.CreateAsync(user, seed.Password);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seeding user '{seed.Email}' failed: {errors}");
            }

            logger.LogInformation("Seeded user {Email}", seed.Email);
        }
    }

    /// <summary>Swarm has no depends_on: the API may start before PostgreSQL accepts connections.</summary>
    private async Task<NpgsqlConnection> OpenWhenAvailableAsync(string connectionString, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + DatabaseWaitLimit;
        var delay = TimeSpan.FromMilliseconds(500);
        while (true)
        {
            var connection = new NpgsqlConnection(connectionString);
            try
            {
                await connection.OpenAsync(ct);
                return connection;
            }
            catch (Exception ex)
            {
                await connection.DisposeAsync();
                if (ex is not (NpgsqlException or TimeoutException) || DateTime.UtcNow >= deadline)
                    throw;

                logger.LogWarning("Database not reachable yet ({Message}), retrying in {Delay}", ex.Message, delay);
                await Task.Delay(delay, ct);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, TimeSpan.FromSeconds(5).Ticks));
            }
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("key", InitializationLockKey);
        await command.ExecuteNonQueryAsync(ct);
    }
}
