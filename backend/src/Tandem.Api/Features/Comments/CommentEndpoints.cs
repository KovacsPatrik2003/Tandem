using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Tandem.Api.Common;
using Tandem.Api.Features.Issues;
using Tandem.Api.Features.Users;
using Tandem.Domain;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.Comments;

public sealed record CommentDto(int Id, UserRefDto Author, string Body, DateTimeOffset CreatedAt);

public sealed record CreateCommentRequest(string Body);

public sealed class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(r => r.Body).NotEmpty().MaximumLength(Comment.BodyMaxLength);
    }
}

public static class CommentEndpoints
{
    public static void MapCommentEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/projects/{key}/issues/{number:int}/comments").WithTags("Comments");

        group.MapGet("/", List);
        group.MapPost("/", Create).Validate<CreateCommentRequest>();
    }

    private static async Task<IResult> List(string key, int number, TandemDbContext db, CancellationToken ct)
    {
        var issueId = await IssueEndpoints.FindIssueIdAsync(db, key, number, ct);
        if (issueId is null)
            return IssueEndpoints.IssueNotFound(key, number);

        return Results.Ok(await db.Comments
            .Where(c => c.IssueId == issueId)
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .Select(c => new CommentDto(c.Id, new UserRefDto(c.Author.Id, c.Author.DisplayName), c.Body, c.CreatedAt))
            .ToListAsync(ct));
    }

    private static async Task<IResult> Create(
        string key, int number, CreateCommentRequest request, ClaimsPrincipal principal, TandemDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var issueId = await IssueEndpoints.FindIssueIdAsync(db, key, number, ct);
        if (issueId is null)
            return IssueEndpoints.IssueNotFound(key, number);

        var author = await db.Users.FindAsync([principal.GetUserId()], ct);
        var comment = new Comment { IssueId = issueId.Value, Author = author!, Body = request.Body, CreatedAt = clock.GetUtcNow() };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/api/projects/{key}/issues/{number}/comments/{comment.Id}",
            new CommentDto(comment.Id, new UserRefDto(author!.Id, author.DisplayName), comment.Body, comment.CreatedAt));
    }
}
