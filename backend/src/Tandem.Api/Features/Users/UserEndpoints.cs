using Microsoft.EntityFrameworkCore;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.Users;

public sealed record UserRefDto(Guid Id, string DisplayName);

public static class UserEndpoints
{
    public static void MapUserEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/users", async (TandemDbContext db, CancellationToken ct) =>
                await db.Users
                    .OrderBy(u => u.DisplayName)
                    .Select(u => new UserRefDto(u.Id, u.DisplayName))
                    .ToListAsync(ct))
            .WithTags("Users");
    }
}
