using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Tandem.Api.Common;
using Tandem.Domain;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.Projects;

public sealed record ProjectDto(int Id, string Key, string Name, string? Description, int IssueCount, DateTimeOffset CreatedAt);

public sealed record CreateProjectRequest(string Key, string Name, string? Description);

public sealed class CreateProjectRequestValidator : AbstractValidator<CreateProjectRequest>
{
    public CreateProjectRequestValidator()
    {
        RuleFor(r => r.Key).NotEmpty()
            .Must(Project.IsValidKey)
            .WithMessage("Key must be 2-10 upper-case letters or digits, starting with a letter.");
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Project.NameMaxLength);
        RuleFor(r => r.Description).MaximumLength(2000);
    }
}

public static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/projects").WithTags("Projects");

        group.MapGet("/", List);
        group.MapGet("/{key}", Get);
        group.MapPost("/", Create).Validate<CreateProjectRequest>();
    }

    private static async Task<List<ProjectDto>> List(TandemDbContext db, CancellationToken ct) =>
        await db.Projects.OrderBy(p => p.Name).Select(ToDto).ToListAsync(ct);

    private static async Task<IResult> Get(string key, TandemDbContext db, CancellationToken ct)
    {
        var project = await db.Projects.Where(p => p.Key == key.ToUpperInvariant()).Select(ToDto).SingleOrDefaultAsync(ct);
        return project is null ? Problems.NotFound($"Project '{key}' not found.") : Results.Ok(project);
    }

    private static async Task<IResult> Create(
        CreateProjectRequest request, TandemDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var project = new Project
        {
            Key = request.Key,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            CreatedAt = clock.GetUtcNow(),
        };
        db.Projects.Add(project);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problems.Conflict($"A project with key '{request.Key}' already exists.");
        }

        return Results.Created($"/api/projects/{project.Key}",
            new ProjectDto(project.Id, project.Key, project.Name, project.Description, 0, project.CreatedAt));
    }

    private static readonly System.Linq.Expressions.Expression<Func<Project, ProjectDto>> ToDto =
        p => new ProjectDto(p.Id, p.Key, p.Name, p.Description, p.Issues.Count, p.CreatedAt);
}
