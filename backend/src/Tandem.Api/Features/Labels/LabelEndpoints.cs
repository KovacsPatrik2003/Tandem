using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Tandem.Api.Common;
using Tandem.Domain;
using Tandem.Infrastructure;

namespace Tandem.Api.Features.Labels;

public sealed record LabelDto(int Id, string Name, string Color);

public sealed record CreateLabelRequest(string Name, string Color);

public sealed class CreateLabelRequestValidator : AbstractValidator<CreateLabelRequest>
{
    public CreateLabelRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Label.NameMaxLength);
        RuleFor(r => r.Color).NotEmpty().Must(Label.IsValidColor).WithMessage("Color must be a hex value like #22c55e.");
    }
}

public static class LabelEndpoints
{
    public static void MapLabelEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/projects/{key}/labels").WithTags("Labels");

        group.MapGet("/", List);
        group.MapPost("/", Create).Validate<CreateLabelRequest>();
        group.MapDelete("/{id:int}", Delete);
    }

    private static async Task<IResult> List(string key, TandemDbContext db, CancellationToken ct)
    {
        var project = await db.FindProjectAsync(key, ct);
        if (project is null)
            return Problems.NotFound($"Project '{key}' not found.");

        return Results.Ok(await db.Labels
            .Where(l => l.ProjectId == project.Id)
            .OrderBy(l => l.Name)
            .Select(l => new LabelDto(l.Id, l.Name, l.Color))
            .ToListAsync(ct));
    }

    private static async Task<IResult> Create(string key, CreateLabelRequest request, TandemDbContext db, CancellationToken ct)
    {
        var project = await db.FindProjectAsync(key, ct);
        if (project is null)
            return Problems.NotFound($"Project '{key}' not found.");

        var label = new Label { ProjectId = project.Id, Name = request.Name.Trim(), Color = request.Color.ToLowerInvariant() };
        db.Labels.Add(label);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problems.Conflict($"Label '{label.Name}' already exists in this project.");
        }

        return Results.Created($"/api/projects/{project.Key}/labels/{label.Id}", new LabelDto(label.Id, label.Name, label.Color));
    }

    private static async Task<IResult> Delete(string key, int id, TandemDbContext db, CancellationToken ct)
    {
        var deleted = await db.Labels
            .Where(l => l.Id == id && l.Project.Key == key.ToUpperInvariant())
            .ExecuteDeleteAsync(ct);
        return deleted == 0 ? Problems.NotFound($"Label {id} not found.") : Results.NoContent();
    }
}
