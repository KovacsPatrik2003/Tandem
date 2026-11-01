using FluentValidation;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Users;
using Tandem.Domain;

namespace Tandem.Api.Features.Issues;

public sealed record IssueSummaryDto(
    int Id,
    string Key,
    int Number,
    string ProjectKey,
    string Title,
    IssueType Type,
    IssueStatus Status,
    IssuePriority Priority,
    UserRefDto? Assignee,
    int Rank,
    DateOnly? DueDate,
    IReadOnlyList<LabelDto> Labels,
    int CommentCount,
    DateTimeOffset UpdatedAt);

public sealed record IssueDetailDto(
    int Id,
    string Key,
    int Number,
    string ProjectKey,
    string Title,
    string? Description,
    IssueType Type,
    IssueStatus Status,
    IssuePriority Priority,
    UserRefDto? Assignee,
    UserRefDto Reporter,
    int Rank,
    DateOnly? DueDate,
    IReadOnlyList<LabelDto> Labels,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record IssueHistoryDto(
    long Id, UserRefDto ChangedBy, DateTimeOffset ChangedAt, string Field, string? OldValue, string? NewValue);

/// <summary>Backlog/board filters; all optional and combined with AND.</summary>
/// <param name="Assignee">A user id, or <c>none</c> for unassigned issues.</param>
/// <param name="Q">Free text matched against the issue number, title and description.</param>
/// <param name="HideOldDone">
/// Leaves out Done issues completed more than <see cref="BoardColumn.DoneRetention"/> ago, as the board does.
/// </param>
public sealed record IssueFilter(
    IssueStatus? Status,
    IssueType? Type,
    IssuePriority? Priority,
    string? Assignee,
    int? LabelId,
    string? Q,
    bool? HideOldDone);

public sealed record CreateIssueRequest(
    string Title,
    string? Description,
    IssueType Type,
    IssueStatus? Status,
    IssuePriority Priority,
    Guid? AssigneeId,
    DateOnly? DueDate,
    IReadOnlyList<int>? LabelIds);

/// <summary>Full replacement of the editable fields.</summary>
public sealed record UpdateIssueRequest(
    string Title,
    string? Description,
    IssueType Type,
    IssueStatus Status,
    IssuePriority Priority,
    Guid? AssigneeId,
    DateOnly? DueDate,
    IReadOnlyList<int>? LabelIds);

/// <summary>Drop target on the board: column and zero-based index within it.</summary>
public sealed record MoveIssueRequest(IssueStatus Status, int Position);

public sealed class CreateIssueRequestValidator : AbstractValidator<CreateIssueRequest>
{
    public CreateIssueRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(Issue.TitleMaxLength);
        RuleFor(r => r.Description).MaximumLength(Issue.DescriptionMaxLength);
        RuleFor(r => r.Type).IsInEnum();
        RuleFor(r => r.Status).IsInEnum();
        RuleFor(r => r.Priority).IsInEnum();
    }
}

public sealed class UpdateIssueRequestValidator : AbstractValidator<UpdateIssueRequest>
{
    public UpdateIssueRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(Issue.TitleMaxLength);
        RuleFor(r => r.Description).MaximumLength(Issue.DescriptionMaxLength);
        RuleFor(r => r.Type).IsInEnum();
        RuleFor(r => r.Status).IsInEnum();
        RuleFor(r => r.Priority).IsInEnum();
    }
}

public sealed class MoveIssueRequestValidator : AbstractValidator<MoveIssueRequest>
{
    public MoveIssueRequestValidator()
    {
        RuleFor(r => r.Status).IsInEnum();
        RuleFor(r => r.Position).GreaterThanOrEqualTo(0);
    }
}
