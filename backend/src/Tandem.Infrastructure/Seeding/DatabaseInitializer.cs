using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tandem.Domain;

namespace Tandem.Infrastructure.Seeding;

public sealed class DatabaseInitializer(
    TandemDbContext db,
    UserManager<User> userManager,
    IOptions<SeedOptions> seedOptions,
    ILogger<DatabaseInitializer> logger)
{
    public async Task MigrateAsync(CancellationToken ct = default)
    {
        logger.LogInformation("Applying database migrations");
        await db.Database.MigrateAsync(ct);
    }

    /// <summary>Creates the configured users if they do not exist yet. Existing users are never modified.</summary>
    public async Task SeedUsersAsync()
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
}
