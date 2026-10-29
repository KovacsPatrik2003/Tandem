using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tandem.Api.Features.Issues;
using Tandem.Api.Features.Projects;

namespace Tandem.Tests.Infrastructure;

public static class ApiClientExtensions
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<T> GetJsonAsync<T>(this HttpClient client, string url) =>
        (await client.GetFromJsonAsync<T>(url, Json))!;

    public static async Task<T> ReadJsonAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<ProjectDto> CreateProjectAsync(this HttpClient client, string? key = null)
    {
        key ??= TandemApiFactory.UniqueProjectKey();
        var response = await client.PostAsJsonAsync("/api/projects", new { key, name = $"Project {key}" });
        response.EnsureSuccessStatusCode();
        return await response.ReadJsonAsync<ProjectDto>();
    }

    public static async Task<IssueDetailDto> CreateIssueAsync(
        this HttpClient client, string projectKey, string title, string status = "Todo", object? extra = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["title"] = title, ["type"] = "Task", ["priority"] = "Medium", ["status"] = status,
        };
        foreach (var property in extra?.GetType().GetProperties() ?? [])
            body[property.Name] = property.GetValue(extra);

        var response = await client.PostAsJsonAsync($"/api/projects/{projectKey}/issues", body);
        response.EnsureSuccessStatusCode();
        return await response.ReadJsonAsync<IssueDetailDto>();
    }
}
