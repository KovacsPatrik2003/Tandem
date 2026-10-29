using System.Net;
using System.Net.Http.Json;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Projects;
using Tandem.Api.Features.Users;
using Tandem.Tests.Infrastructure;

namespace Tandem.Tests;

[Collection(ApiCollection.Name)]
public sealed class ProjectTests(TandemApiFactory factory)
{
    [Fact]
    public async Task Created_project_is_listed_and_retrievable_case_insensitively()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var created = await client.CreateProjectAsync();

        var all = await client.GetJsonAsync<List<ProjectDto>>("/api/projects");
        Assert.Contains(all, p => p.Key == created.Key);
        var single = await client.GetJsonAsync<ProjectDto>($"/api/projects/{created.Key.ToLowerInvariant()}");
        Assert.Equal(created.Id, single.Id);
    }

    [Fact]
    public async Task Duplicate_key_returns_409()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();

        var response = await client.PostAsJsonAsync("/api/projects", new { key = project.Key, name = "Again" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("tan", "Lower case")]
    [InlineData("TAN", "")]
    public async Task Invalid_project_returns_validation_problem(string key, string name)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/projects", new { key, name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_project_returns_404()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/projects/NOPE1")).StatusCode);
    }

    [Fact]
    public async Task Labels_can_be_created_listed_and_deleted()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var url = $"/api/projects/{project.Key}/labels";

        var label = await (await client.PostAsJsonAsync(url, new { name = "bug", color = "#EF4444" })).ReadJsonAsync<LabelDto>();
        var duplicate = await client.PostAsJsonAsync(url, new { name = "bug", color = "#000000" });
        var invalidColor = await client.PostAsJsonAsync(url, new { name = "x", color = "red" });

        Assert.Equal("#ef4444", label.Color);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidColor.StatusCode);
        Assert.Single(await client.GetJsonAsync<List<LabelDto>>(url));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{url}/{label.Id}")).StatusCode);
        Assert.Empty(await client.GetJsonAsync<List<LabelDto>>(url));
    }

    [Fact]
    public async Task Users_endpoint_lists_both_seeded_users()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var users = await client.GetJsonAsync<List<UserRefDto>>("/api/users");

        Assert.Equal(["Alice", "Bob"], users.Select(u => u.DisplayName));
    }
}
