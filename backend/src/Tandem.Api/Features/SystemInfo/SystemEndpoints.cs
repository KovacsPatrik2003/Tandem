using System.Net;
using System.Reflection;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.SystemInfo;

/// <summary>Which API replica answered, so scaling and failover can be watched from the UI.</summary>
public sealed record SystemInfoDto(
    string Instance,
    string? Node,
    string Version,
    DateTimeOffset StartedAt,
    bool DatabaseReachable);

/// <summary>Identity of this API process; resolved once at startup.</summary>
public sealed class ServerInstance(TimeProvider time, IConfiguration configuration)
{
    public const string ServedByHeader = "X-Served-By";

    /// <summary>In the Swarm stack the hostname template makes this the task name, e.g. tandemswarm_api.2.</summary>
    /// <remarks>Not Environment.MachineName: on Linux it stops at the first dot ("tandemswarm_api").</remarks>
    public string Name { get; } = Dns.GetHostName();

    public string? Node { get; } = configuration["NODE_HOSTNAME"];

    public string Version { get; } = NonEmpty(configuration["APP_VERSION"]) ?? AssemblyVersion();

    public DateTimeOffset StartedAt { get; } = time.GetUtcNow();

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    // The SDK appends "+<commit>" to the informational version; only the version itself is shown.
    private static string AssemblyVersion() =>
        typeof(ServerInstance).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0] ?? "dev";
}

public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/system/info", async (ServerInstance instance, TandemDbContext db, CancellationToken ct) =>
                new SystemInfoDto(
                    instance.Name,
                    instance.Node,
                    instance.Version,
                    instance.StartedAt,
                    await db.Database.CanConnectAsync(ct)))
            .WithTags("System");
    }

    /// <summary>Tags every response (errors included) with the replica that produced it.</summary>
    public static IApplicationBuilder UseServedByHeader(this IApplicationBuilder app)
    {
        var name = app.ApplicationServices.GetRequiredService<ServerInstance>().Name;
        return app.Use((context, next) =>
        {
            // OnStarting: the exception handler clears headers set earlier in the pipeline.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[ServerInstance.ServedByHeader] = name;
                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
