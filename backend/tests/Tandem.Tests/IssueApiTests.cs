using System.Net;
using System.Net.Http.Json;
using Tandem.Api.Features.Comments;
using Tandem.Api.Features.Issues;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Users;
using Tandem.Domain;
using Tandem.Tests.Infrastructure;

namespace Tandem.Tests;

[Collection(ApiCollection.Name)]
public sealed class IssueApiTests(TandemApiFactory factory)
{
    [Fact]
    public async Task Issues_are_numbered_sequentially_per_project()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var first = await client.CreateProjectAsync();
        var second = await client.CreateProjectAsync();

        var a = await client.CreateIssueAsync(first.Key, "A");
        var b = await client.CreateIssueAsync(first.Key, "B");
        var c = await client.CreateIssueAsync(second.Key, "C");

        Assert.Equal($"{first.Key}-1", a.Key);
        Assert.Equal($"{first.Key}-2", b.Key);
        Assert.Equal($"{second.Key}-1", c.Key);
        Assert.Equal("Alice", a.Reporter.DisplayName);
    }

    [Fact]
    public async Task Concurrent_creates_get_unique_gapless_numbers()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();

        var issues = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => client.CreateIssueAsync(project.Key, $"Issue {i}")));

        Assert.Equal(Enumerable.Range(1, 20), issues.Select(i => i.Number).Order());
    }

    [Fact]
    public async Task Update_changes_fields_and_writes_history()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var users = await client.GetJsonAsync<List<UserRefDto>>("/api/users");
        var bob = users.Single(u => u.DisplayName == "Bob");
        var label = await (await client.PostAsJsonAsync($"/api/projects/{project.Key}/labels",
            new { name = "backend", color = "#0ea5e9" })).ReadJsonAsync<LabelDto>();
        var issue = await client.CreateIssueAsync(project.Key, "Original");

        var response = await client.PutAsJsonAsync($"/api/projects/{project.Key}/issues/{issue.Number}", new
        {
            title = "Renamed",
            description = "Some **markdown**",
            type = "Bug",
            status = "InProgress",
            priority = "High",
            assigneeId = bob.Id,
            dueDate = "2026-12-31",
            labelIds = new[] { label.Id },
        });

        response.EnsureSuccessStatusCode();
        var updated = await response.ReadJsonAsync<IssueDetailDto>();
        Assert.Equal(("Renamed", IssueType.Bug, IssueStatus.InProgress, "Bob"),
            (updated.Title, updated.Type, updated.Status, updated.Assignee?.DisplayName));
        Assert.Equal(new DateOnly(2026, 12, 31), updated.DueDate);
        Assert.Equal(["backend"], updated.Labels.Select(l => l.Name));

        var history = await client.GetJsonAsync<List<IssueHistoryDto>>(
            $"/api/projects/{project.Key}/issues/{issue.Number}/history");
        Assert.Equal(
            ["Assignee", "Description", "DueDate", "Labels", "Priority", "Status", "Title", "Type"],
            history.Select(h => h.Field).Order());
        Assert.Contains(history, h => h is { Field: "Status", OldValue: "Todo", NewValue: "InProgress" });
        Assert.All(history, h => Assert.Equal("Alice", h.ChangedBy.DisplayName));
    }

    [Fact]
    public async Task Update_rejects_labels_of_another_project()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var other = await client.CreateProjectAsync();
        var foreignLabel = await (await client.PostAsJsonAsync($"/api/projects/{other.Key}/labels",
            new { name = "x", color = "#000000" })).ReadJsonAsync<LabelDto>();
        var issue = await client.CreateIssueAsync(project.Key, "Issue");

        var response = await client.PutAsJsonAsync($"/api/projects/{project.Key}/issues/{issue.Number}", new
        {
            title = "Issue", type = "Task", status = "Todo", priority = "Medium", labelIds = new[] { foreignLabel.Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Move_reorders_target_column_and_records_status_change()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var a = await client.CreateIssueAsync(project.Key, "A", "Review");
        var b = await client.CreateIssueAsync(project.Key, "B", "Review");
        var moved = await client.CreateIssueAsync(project.Key, "Moved", "Todo");

        var response = await client.PostAsJsonAsync(
            $"/api/projects/{project.Key}/issues/{moved.Number}/move", new { status = "Review", position = 1 });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var column = await client.GetJsonAsync<List<IssueSummaryDto>>($"/api/projects/{project.Key}/issues?status=Review");
        Assert.Equal([a.Number, moved.Number, b.Number], column.Select(i => i.Number));
        var history = await client.GetJsonAsync<List<IssueHistoryDto>>(
            $"/api/projects/{project.Key}/issues/{moved.Number}/history");
        Assert.Contains(history, h => h is { Field: "Status", OldValue: "Todo", NewValue: "Review" });
    }

    [Fact]
    public async Task Backlog_filters_combine()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var users = await client.GetJsonAsync<List<UserRefDto>>("/api/users");
        var alice = users.Single(u => u.DisplayName == "Alice");
        var label = await (await client.PostAsJsonAsync($"/api/projects/{project.Key}/labels",
            new { name = "ui", color = "#22c55e" })).ReadJsonAsync<LabelDto>();

        var login = await client.CreateIssueAsync(project.Key, "Login page broken",
            extra: new { type = "Bug", priority = "Critical", assigneeId = alice.Id, labelIds = new[] { label.Id } });
        var percent = await client.CreateIssueAsync(project.Key, "Show 100% progress",
            extra: new { description = "Progress bar for the login flow" });
        await client.CreateIssueAsync(project.Key, "Unrelated");

        async Task<int[]> Search(string query) =>
            (await client.GetJsonAsync<List<IssueSummaryDto>>($"/api/projects/{project.Key}/issues?{query}"))
            .Select(i => i.Number).Order().ToArray();

        Assert.Equal([login.Number, percent.Number], await Search("q=LOGIN"));
        Assert.Equal([percent.Number], await Search("q=100%25"));
        Assert.Equal([login.Number], await Search($"q=login&assignee={alice.Id}"));
        Assert.Equal([percent.Number], await Search("q=login&assignee=none"));
        Assert.Equal([login.Number], await Search("type=Bug&priority=Critical"));
        Assert.Equal([login.Number], await Search($"labelId={label.Id}"));
        Assert.Equal([percent.Number], await Search($"q={project.Key}-{percent.Number}"));
    }

    [Fact]
    public async Task Comments_are_added_and_listed_in_order()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync(TandemApiFactory.BobEmail);
        var project = await alice.CreateProjectAsync();
        var issue = await alice.CreateIssueAsync(project.Key, "Discuss");
        var url = $"/api/projects/{project.Key}/issues/{issue.Number}/comments";

        (await alice.PostAsJsonAsync(url, new { body = "First" })).EnsureSuccessStatusCode();
        (await bob.PostAsJsonAsync(url, new { body = "Second" })).EnsureSuccessStatusCode();
        var empty = await bob.PostAsJsonAsync(url, new { body = "" });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var comments = await alice.GetJsonAsync<List<CommentDto>>(url);
        Assert.Equal([("Alice", "First"), ("Bob", "Second")], comments.Select(c => (c.Author.DisplayName, c.Body)));
    }

    [Fact]
    public async Task Unknown_issue_returns_404()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/projects/{project.Key}/issues/999")).StatusCode);
    }
}
