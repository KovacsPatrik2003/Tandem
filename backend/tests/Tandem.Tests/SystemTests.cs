using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Tandem.Api.Features.SystemInfo;
using Tandem.Infrastructure;
using Tandem.Infrastructure.Seeding;
using Tandem.Tests.Infrastructure;

namespace Tandem.Tests;

[Collection(ApiCollection.Name)]
public sealed class SystemTests(TandemApiFactory factory)
{
    [Fact]
    public async Task Liveness_endpoint_is_healthy_without_auth()
    {
        var response = await factory.CreateClient().GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Every_response_names_the_serving_instance()
    {
        var client = factory.CreateClient();

        var ok = await client.GetAsync("/health/live");
        var unauthorized = await client.GetAsync("/api/system/info");

        Assert.Equal(Dns.GetHostName(), ok.Headers.GetValues(ServerInstance.ServedByHeader).Single());
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(Dns.GetHostName(), unauthorized.Headers.GetValues(ServerInstance.ServedByHeader).Single());
    }

    [Fact]
    public async Task System_info_describes_the_instance()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var info = await client.GetJsonAsync<SystemInfoDto>("/api/system/info");

        Assert.Equal(Dns.GetHostName(), info.Instance);
        Assert.False(string.IsNullOrWhiteSpace(info.Version));
        Assert.True(info.DatabaseReachable);
        Assert.True(info.StartedAt <= DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData(null, "secret")]
    [InlineData("from-secret", "from-secret")]
    public void Connection_string_takes_the_password_from_Database_Password(string? secret, string expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=db;Database=tandem;Username=tandem;Password=secret",
                ["Database:Password"] = secret,
            })
            .Build();

        var builder = new NpgsqlConnectionStringBuilder(DependencyInjection.BuildConnectionString(configuration));

        Assert.Equal(expected, builder.Password);
        Assert.Equal("db", builder.Host);
    }

    [Fact]
    public void Connection_string_password_may_contain_separators()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=db;Database=tandem;Username=tandem",
                ["Database:Password"] = "a;b='c\"",
            })
            .Build();

        var builder = new NpgsqlConnectionStringBuilder(DependencyInjection.BuildConnectionString(configuration));

        Assert.Equal("a;b='c\"", builder.Password);
    }

    [Fact]
    public async Task Concurrent_initialization_on_a_fresh_database_creates_everything_once()
    {
        var database = "init_" + Guid.NewGuid().ToString("N")[..8];
        await using (var admin = new NpgsqlConnection(factory.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = database }
            .ConnectionString;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString,
                ["Seed:Users:0:Email"] = "init@test.local",
                ["Seed:Users:0:Password"] = TandemApiFactory.Password,
            })
            .Build();

        // Two service providers = two independent "replicas" with their own key ring caches.
        var replicas = Enumerable.Range(0, 2).Select(_ => BuildServices(configuration)).ToList();
        try
        {
            await Task.WhenAll(replicas.Select(async services =>
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
            }));

            await using var check = replicas[0].CreateAsyncScope();
            var db = check.ServiceProvider.GetRequiredService<TandemDbContext>();
            Assert.Equal(1, await db.Users.CountAsync(u => u.Email == "init@test.local"));
            Assert.Equal(1, await db.DataProtectionKeys.CountAsync());
        }
        finally
        {
            foreach (var services in replicas)
                await services.DisposeAsync();
        }
    }

    private static ServiceProvider BuildServices(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}
