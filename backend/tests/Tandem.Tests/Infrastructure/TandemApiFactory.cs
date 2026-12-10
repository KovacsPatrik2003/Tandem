using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Tandem.Tests.Infrastructure;

/// <summary>Runs the API against a throwaway PostgreSQL container shared by all tests in the collection.</summary>
public sealed class TandemApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test-Password-1";
    public const string AliceEmail = "alice@test.local";
    public const string BobEmail = "bob@test.local";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17.12-alpine3.25").Build();

    public async Task InitializeAsync() => await _db.StartAsync();

    public string ConnectionString => _db.GetConnectionString();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
        builder.UseSetting("APPLY_MIGRATIONS", "true");
        builder.UseSetting("Seed:Users:0:Email", AliceEmail);
        builder.UseSetting("Seed:Users:0:Password", Password);
        builder.UseSetting("Seed:Users:0:DisplayName", "Alice");
        builder.UseSetting("Seed:Users:1:Email", BobEmail);
        builder.UseSetting("Seed:Users:1:Password", Password);
        builder.UseSetting("Seed:Users:1:DisplayName", "Bob");
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email = AliceEmail)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Tests share one database, so every test works in its own project.</summary>
    public static string UniqueProjectKey() => "P" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TandemApiFactory>
{
    public const string Name = "api";
}
