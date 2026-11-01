using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tandem.Api.Common;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Users;
using Tandem.Domain;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.Issues;

public static class IssueEndpoints
{
    public static void MapIssueEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/projects/{key}/issues").WithTags("Issues");

        group.MapGet("/", List);
        group.MapPost("/", Create).Validate<CreateIssueRequest>();
        group.MapGet("/{number:int}", Get);
        group.MapPut("/{number:int}", Update).Validate<UpdateIssueRequest>();
        group.MapPost("/{number:int}/move", Move).Validate<MoveIssueRequest>();
        group.MapGet("/{number:int}/history", History);

        api.MapGet("/issues", ListAll).WithTags("Issues");
    }

    private static async Task<IResult> List(
        string key, [AsParameters] IssueFilter filter, TandemDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var project = await db.FindProjectAsync(key, ct);
        if (project is null)
            return ProjectNotFound(key);

        return await ListAsync(db.Issues.Where(i => i.ProjectId == project.Id), filter, clock, ct);
    }

    /// <summary>Issues of every project (optionally one, by key); the board and the backlog show them together.</summary>
    private static Task<IResult> ListAll(
        string? project, [AsParameters] IssueFilter filter, TandemDbContext db, TimeProvider clock, CancellationToken ct) =>
        ListAsync(
            string.IsNullOrWhiteSpace(project) ? db.Issues : db.Issues.Where(i => i.Project.Key == project.ToUpperInvariant()),
            filter, clock, ct);

    private static async Task<IResult> ListAsync(
        IQueryable<Issue> query, IssueFilter filter, TimeProvider clock, CancellationToken ct)
    {
        if (filter.HideOldDone == true)
            query = query.Where(ShownOnBoard(clock.GetUtcNow()));
        if (filter.Status is { } status)
            query = query.Where(i => i.Status == status);
        if (filter.Type is { } type)
            query = query.Where(i => i.Type == type);
        if (filter.Priority is { } priority)
            query = query.Where(i => i.Priority == priority);
        if (filter.LabelId is { } labelId)
            query = query.Where(i => i.Labels.Any(l => l.Id == labelId));
        if (string.Equals(filter.Assignee, "none", StringComparison.OrdinalIgnoreCase))
            query = query.Where(i => i.AssigneeId == null);
        else if (Guid.TryParse(filter.Assignee, out var assigneeId))
            query = query.Where(i => i.AssigneeId == assigneeId);
        else if (!string.IsNullOrEmpty(filter.Assignee))
            return Problems.Invalid("assignee", "Assignee must be a user id or 'none'.");

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var text = filter.Q.Trim();
            var pattern = $"%{EscapeLike(text)}%";
            var (numberKey, number) = ParseIssueRef(text);
            query = query.Where(i =>
                (i.Number == number && (numberKey == null || i.Project.Key == numberKey))
                || EF.Functions.ILike(i.Title, pattern, @"\")
                || EF.Functions.ILike(i.Description ?? "", pattern, @"\"));
        }

        var issues = await query
            .OrderBy(i => i.Rank).ThenBy(i => i.Id)
            .Select(ToSummary())
            .ToListAsync(ct);
        return Results.Ok(issues);
    }

    private static async Task<IResult> Get(string key, int number, TandemDbContext db, CancellationToken ct)
    {
        var issue = await LoadIssueAsync(db, key, number, ct);
        return issue is null ? IssueNotFound(key, number) : Results.Ok(ToDetail(issue));
    }

    private static async Task<IResult> Create(
        string key, CreateIssueRequest request, ClaimsPrincipal principal, TandemDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var project = await db.FindProjectAsync(key, ct);
        if (project is null)
            return ProjectNotFound(key);

        var (assignee, labels, error) = await ResolveReferencesAsync(db, project.Id, request.AssigneeId, request.LabelIds, ct);
        if (error is not null)
            return error;

        var status = request.Status ?? IssueStatus.Backlog;
        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var issue = new Issue
        {
            ProjectId = project.Id,
            Number = await db.AllocateIssueNumberAsync(project.Id, ct),
            Title = request.Title.Trim(),
            Description = NullIfBlank(request.Description),
            Type = request.Type,
            Status = status,
            Priority = request.Priority,
            Assignee = assignee,
            ReporterId = principal.GetUserId(),
            Rank = await NextRankAsync(db, status, ct),
            DueDate = request.DueDate,
            CreatedAt = now,
            UpdatedAt = now,
            CompletedAt = status == IssueStatus.Done ? now : null,
            Labels = labels,
        };
        db.Issues.Add(issue);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var created = (await LoadIssueAsync(db, project.Key, issue.Number, ct))!;
        return Results.Created($"/api/projects/{project.Key}/issues/{issue.Number}", ToDetail(created));
    }

    private static async Task<IResult> Update(
        string key, int number, UpdateIssueRequest request, ClaimsPrincipal principal, TandemDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var issue = await LoadIssueAsync(db, key, number, ct);
        if (issue is null)
            return IssueNotFound(key, number);

        var (assignee, labels, error) = await ResolveReferencesAsync(db, issue.ProjectId, request.AssigneeId, request.LabelIds, ct);
        if (error is not null)
            return error;

        // A status change through the form puts the issue at the bottom of its new column.
        if (request.Status != issue.Status)
            issue.Rank = await NextRankAsync(db, request.Status, ct);

        var edit = new IssueEdit(
            request.Title.Trim(), NullIfBlank(request.Description), request.Type, request.Status, request.Priority,
            assignee, request.DueDate, labels);
        if (issue.Update(edit, principal.GetUserId(), clock.GetUtcNow()))
            await db.SaveChangesAsync(ct);

        return Results.Ok(ToDetail(issue));
    }

    private static async Task<IResult> Move(
        string key, int number, MoveIssueRequest request, ClaimsPrincipal principal, TandemDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var issue = await db.Issues.SingleOrDefaultAsync(i => i.Project.Key == key.ToUpperInvariant() && i.Number == number, ct);
        if (issue is null)
            return IssueNotFound(key, number);

        var now = clock.GetUtcNow();
        // Columns are shared by all projects: the board shows every project's issues in one order.
        // The position counts only the cards the board shows, so the Done issues it hides go below them.
        var column = await db.Issues
            .Where(i => i.Status == request.Status && i.Id != issue.Id)
            .OrderByDescending(ShownOnBoard(now)).ThenBy(i => i.Rank).ThenBy(i => i.Id)
            .ToListAsync(ct);

        issue.MoveTo(request.Status, principal.GetUserId(), now);
        BoardColumn.Place(column, issue, request.Position);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static async Task<IResult> History(string key, int number, TandemDbContext db, CancellationToken ct)
    {
        var issueId = await FindIssueIdAsync(db, key, number, ct);
        if (issueId is null)
            return IssueNotFound(key, number);

        return Results.Ok(await db.IssueHistory
            .Where(h => h.IssueId == issueId)
            .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Select(h => new IssueHistoryDto(
                h.Id, new UserRefDto(h.ChangedBy.Id, h.ChangedBy.DisplayName), h.ChangedAt, h.Field, h.OldValue, h.NewValue))
            .ToListAsync(ct));
    }

    internal static Task<int?> FindIssueIdAsync(TandemDbContext db, string key, int number, CancellationToken ct) =>
        db.Issues
            .Where(i => i.Project.Key == key.ToUpperInvariant() && i.Number == number)
            .Select(i => (int?)i.Id)
            .SingleOrDefaultAsync(ct);

    internal static IResult IssueNotFound(string key, int number) =>
        Problems.NotFound($"Issue {Issue.FormatKey(key.ToUpperInvariant(), number)} not found.");

    private static IResult ProjectNotFound(string key) => Problems.NotFound($"Project '{key}' not found.");

    private static Task<Issue?> LoadIssueAsync(TandemDbContext db, string key, int number, CancellationToken ct) =>
        db.Issues
            .Include(i => i.Project)
            .Include(i => i.Assignee)
            .Include(i => i.Reporter)
            .Include(i => i.Labels)
            .AsSplitQuery()
            .SingleOrDefaultAsync(i => i.Project.Key == key.ToUpperInvariant() && i.Number == number, ct);

    private static async Task<(User? Assignee, List<Label> Labels, IResult? Error)> ResolveReferencesAsync(
        TandemDbContext db, int projectId, Guid? assigneeId, IReadOnlyList<int>? labelIds, CancellationToken ct)
    {
        User? assignee = null;
        if (assigneeId is { } id)
        {
            assignee = await db.Users.FindAsync([id], ct);
            if (assignee is null)
                return (null, [], Problems.Invalid("assigneeId", "Assignee does not exist."));
        }

        var ids = labelIds?.Distinct().ToList() ?? [];
        var labels = ids.Count == 0
            ? []
            : await db.Labels.Where(l => l.ProjectId == projectId && ids.Contains(l.Id)).ToListAsync(ct);
        if (labels.Count != ids.Count)
            return (null, [], Problems.Invalid("labelIds", "One or more labels do not exist in this project."));

        return (assignee, labels, null);
    }

    /// <summary>The bottom of a status column; ranks are shared by all projects.</summary>
    private static async Task<int> NextRankAsync(TandemDbContext db, IssueStatus status, CancellationToken ct) =>
        (await db.Issues
            .Where(i => i.Status == status)
            .MaxAsync(i => (int?)i.Rank, ct) ?? -1) + 1;

    /// <summary>Whether the board shows the issue: Done issues drop off <see cref="BoardColumn.DoneRetention"/> after completion.</summary>
    private static Expression<Func<Issue, bool>> ShownOnBoard(DateTimeOffset now)
    {
        var cutoff = now - BoardColumn.DoneRetention;
        return i => i.Status != IssueStatus.Done || i.CompletedAt >= cutoff;
    }

    /// <summary>Accepts "12", "#12" or "TAN-12" as an issue number search; a key prefix also narrows the project.</summary>
    private static (string? ProjectKey, int? Number) ParseIssueRef(string text)
    {
        var dash = text.LastIndexOf('-');
        string? projectKey = dash > 0 ? text[..dash].ToUpperInvariant() : null;
        var candidate = dash > 0 ? text[(dash + 1)..] : text.TrimStart('#');
        return int.TryParse(candidate, out var number) ? (projectKey, number) : (null, null);
    }

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private static Expression<Func<Issue, IssueSummaryDto>> ToSummary() => i => new IssueSummaryDto(
        i.Id,
        Issue.FormatKey(i.Project.Key, i.Number),
        i.Number,
        i.Project.Key,
        i.Title,
        i.Type,
        i.Status,
        i.Priority,
        i.Assignee == null ? null : new UserRefDto(i.Assignee.Id, i.Assignee.DisplayName),
        i.Rank,
        i.DueDate,
        i.Labels.OrderBy(l => l.Name).Select(l => new LabelDto(l.Id, l.Name, l.Color)).ToList(),
        i.Comments.Count,
        i.UpdatedAt);

    private static IssueDetailDto ToDetail(Issue i) => new(
        i.Id,
        Issue.FormatKey(i.Project.Key, i.Number),
        i.Number,
        i.Project.Key,
        i.Title,
        i.Description,
        i.Type,
        i.Status,
        i.Priority,
        i.Assignee is null ? null : new UserRefDto(i.Assignee.Id, i.Assignee.DisplayName),
        new UserRefDto(i.Reporter.Id, i.Reporter.DisplayName),
        i.Rank,
        i.DueDate,
        i.Labels.OrderBy(l => l.Name).Select(l => new LabelDto(l.Id, l.Name, l.Color)).ToList(),
        i.CreatedAt,
        i.UpdatedAt);
}
