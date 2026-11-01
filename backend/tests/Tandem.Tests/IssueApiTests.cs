using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tandem.Api.Features.Comments;
using Tandem.Api.Features.Issues;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Users;
using Tandem.Domain;
using Tandem.Infrastructure;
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
        var a = await client.CreateIssueAsync(project.Key, "A", "CodeReview");
        var b = await client.CreateIssueAsync(project.Key, "B", "CodeReview");
        var moved = await client.CreateIssueAsync(project.Key, "Moved", "Todo");
        // The column is shared with other projects, so aim right before B.
        var position = (await client.GetJsonAsync<List<IssueSummaryDto>>("/api/issues?status=CodeReview"))
            .FindIndex(i => i.Id == b.Id);

        var response = await client.PostAsJsonAsync(
            $"/api/projects/{project.Key}/issues/{moved.Number}/move", new { status = "CodeReview", position });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var column = await client.GetJsonAsync<List<IssueSummaryDto>>($"/api/projects/{project.Key}/issues?status=CodeReview");
        Assert.Equal([a.Number, moved.Number, b.Number], column.Select(i => i.Number));
        var history = await client.GetJsonAsync<List<IssueHistoryDto>>(
            $"/api/projects/{project.Key}/issues/{moved.Number}/history");
        Assert.Contains(history, h => h is { Field: "Status", OldValue: "Todo", NewValue: "CodeReview" });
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
    public async Task All_issues_share_one_order_per_status_across_projects()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var first = await client.CreateProjectAsync();
        var second = await client.CreateProjectAsync();
        var a = await client.CreateIssueAsync(first.Key, "A", "CodeReview");
        var b = await client.CreateIssueAsync(second.Key, "B", "CodeReview");
        var c = await client.CreateIssueAsync(first.Key, "C", "CodeReview");
        int[] mine = [a.Id, b.Id, c.Id];

        // Other tests share the database, so only the relative order of these issues is checked.
        Task<List<IssueSummaryDto>> Column() => client.GetJsonAsync<List<IssueSummaryDto>>("/api/issues?status=CodeReview");

        var column = await Column();
        Assert.Equal([a.Key, b.Key, c.Key], column.Where(i => mine.Contains(i.Id)).Select(i => i.Key));
        Assert.Equal(second.Key, column.Single(i => i.Id == b.Id).ProjectKey);

        var response = await client.PostAsJsonAsync(
            $"/api/projects/{first.Key}/issues/{c.Number}/move",
            new { status = "CodeReview", position = column.FindIndex(i => i.Id == a.Id) });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([c.Key, a.Key, b.Key], (await Column()).Where(i => mine.Contains(i.Id)).Select(i => i.Key));
    }

    [Fact]
    public async Task Board_hides_done_issues_completed_long_ago()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var todo = await client.CreateIssueAsync(project.Key, "Todo");
        var recent = await client.CreateIssueAsync(project.Key, "Recent", "Done");
        var old = await client.CreateIssueAsync(project.Key, "Old", "Done");
        await CompleteLongAgoAsync(old.Id);

        async Task<int[]> Numbers(string query) =>
            (await client.GetJsonAsync<List<IssueSummaryDto>>($"/api/issues?project={project.Key}&{query}"))
            .Select(i => i.Number).Order().ToArray();

        Assert.Equal([todo.Number, recent.Number], await Numbers("hideOldDone=true"));
        Assert.Equal([todo.Number, recent.Number, old.Number], await Numbers("hideOldDone=false"));
    }

    [Fact]
    public async Task Move_into_done_lands_among_the_issues_the_board_shows()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var project = await client.CreateProjectAsync();
        var old = await client.CreateIssueAsync(project.Key, "Old", "Done");
        var first = await client.CreateIssueAsync(project.Key, "First", "Done");
        var second = await client.CreateIssueAsync(project.Key, "Second", "Done");
        var moved = await client.CreateIssueAsync(project.Key, "Moved", "InProgress");
        await CompleteLongAgoAsync(old.Id);
        int[] mine = [old.Id, first.Id, second.Id, moved.Id];

        Task<List<IssueSummaryDto>> Done(bool hideOld) =>
            client.GetJsonAsync<List<IssueSummaryDto>>($"/api/issues?status=Done&hideOldDone={hideOld}");
        // Dropped right before Second on the board, which does not show Old.
        var position = (await Done(hideOld: true)).FindIndex(i => i.Id == second.Id);

        var response = await client.PostAsJsonAsync(
            $"/api/projects/{project.Key}/issues/{moved.Number}/move", new { status = "Done", position });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // Other tests share the database, so only the relative order of these issues is checked.
        Assert.Equal([first.Key, moved.Key, second.Key, old.Key],
            (await Done(hideOld: false)).Where(i => mine.Contains(i.Id)).Select(i => i.Key));
    }

    [Fact]
    public async Task All_issues_filter_by_project_and_issue_key()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var first = await client.CreateProjectAsync();
        var second = await client.CreateProjectAsync();
        var a = await client.CreateIssueAsync(first.Key, $"Spec {first.Key}");
        var b = await client.CreateIssueAsync(second.Key, $"Spec {first.Key}");

        async Task<string[]> Search(string query) =>
            (await client.GetJsonAsync<List<IssueSummaryDto>>($"/api/issues?{query}")).Select(i => i.Key).Order().ToArray();

        Assert.Equal(new[] { a.Key, b.Key }.Order(), await Search($"q=Spec%20{first.Key}"));
        Assert.Equal([b.Key], await Search($"project={second.Key.ToLowerInvariant()}"));
        // Both issues are number 1; the key prefix picks the project.
        Assert.Equal([a.Key], await Search($"q={first.Key}-{a.Number}"));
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

    /// <summary>Backdates the issue's completion past the board's retention.</summary>
    private async Task CompleteLongAgoAsync(int issueId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TandemDbContext>();
        var longAgo = DateTimeOffset.UtcNow - BoardColumn.DoneRetention - TimeSpan.FromDays(1);
        await db.Issues.Where(i => i.Id == issueId).ExecuteUpdateAsync(s => s.SetProperty(i => i.CompletedAt, longAgo));
    }
}
