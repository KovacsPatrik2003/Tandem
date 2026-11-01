using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Tandem.Api.Features.Auth;
using Tandem.Domain;
using Tandem.Tests.Infrastructure;

namespace Tandem.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthTests(TandemApiFactory factory)
{
    [Fact]
    public async Task Login_with_valid_credentials_returns_current_user()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = TandemApiFactory.AliceEmail, password = TandemApiFactory.Password });

        response.EnsureSuccessStatusCode();
        var me = await client.GetJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.Equal("Alice", me.DisplayName);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = TandemApiFactory.BobEmail, password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_invalid_body_returns_validation_problem()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "not-an-email", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Protected_endpoint_without_cookie_returns_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_clears_the_session()
    {
        var client = await factory.CreateAuthenticatedClientAsync(TandemApiFactory.BobEmail);

        (await client.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Change_password_replaces_the_old_password_and_keeps_the_session()
    {
        // Own user, so the shared seed users keep their password for the other tests.
        var email = await CreateUserAsync();
        var client = await factory.CreateAuthenticatedClientAsync(email);

        var response = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = TandemApiFactory.Password, newPassword = "New-Password-2" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        (await client.GetAsync("/api/auth/me")).EnsureSuccessStatusCode();
        var oldLogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email, password = TandemApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        var newLogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email, password = "New-Password-2" });
        newLogin.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Change_password_with_wrong_current_password_returns_validation_problem()
    {
        var client = await factory.CreateAuthenticatedClientAsync(await CreateUserAsync());

        var response = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "Wrong-Password-1", newPassword = "New-Password-2" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Change_password_with_weak_new_password_returns_validation_problem()
    {
        var client = await factory.CreateAuthenticatedClientAsync(await CreateUserAsync());

        var response = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = TandemApiFactory.Password, newPassword = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Theme_preference_defaults_to_system_and_can_be_changed()
    {
        var client = await factory.CreateAuthenticatedClientAsync(await CreateUserAsync());
        Assert.Equal(ThemePreference.System, (await client.GetJsonAsync<CurrentUserDto>("/api/auth/me")).Theme);

        var response = await client.PutAsJsonAsync("/api/auth/preferences", new { theme = "Dark" });

        response.EnsureSuccessStatusCode();
        Assert.Equal(ThemePreference.Dark, (await response.ReadJsonAsync<CurrentUserDto>()).Theme);
        Assert.Equal(ThemePreference.Dark, (await client.GetJsonAsync<CurrentUserDto>("/api/auth/me")).Theme);
    }

    [Fact]
    public async Task Theme_preference_rejects_unknown_values()
    {
        var client = await factory.CreateAuthenticatedClientAsync(await CreateUserAsync());

        var response = await client.PutAsJsonAsync("/api/auth/preferences", new { theme = "Purple" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    private async Task<string> CreateUserAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@test.local";
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var result = await userManager.CreateAsync(
            new User { UserName = email, Email = email, EmailConfirmed = true, DisplayName = email },
            TandemApiFactory.Password);
        Assert.True(result.Succeeded);
        return email;
    }
}
