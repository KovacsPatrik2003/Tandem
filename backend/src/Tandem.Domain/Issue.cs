namespace Tandem.Domain;

public class Issue
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 50_000;

    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    /// <summary>Sequence number unique within the project; the key is <c>{Project.Key}-{Number}</c>.</summary>
    public int Number { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Markdown.</summary>
    public string? Description { get; set; }

    public IssueType Type { get; set; }
    public IssueStatus Status { get; set; }
    public IssuePriority Priority { get; set; }

    public Guid? AssigneeId { get; set; }
    public User? Assignee { get; set; }

    public Guid ReporterId { get; set; }
    public User Reporter { get; set; } = null!;

    /// <summary>Position within the status column, ascending.</summary>
    public int Rank { get; set; }

    public DateOnly? DueDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>When the issue last moved into <see cref="IssueStatus.Done"/>; <c>null</c> while it is not done.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    public ICollection<Label> Labels { get; set; } = [];
    public ICollection<Comment> Comments { get; set; } = [];
    public ICollection<IssueHistory> History { get; set; } = [];

    public static string FormatKey(string projectKey, int number) => $"{projectKey}-{number}";

    /// <summary>
    /// Applies the edited fields and records one history entry per changed field.
    /// <see cref="Assignee"/> and <see cref="Labels"/> must be loaded.
    /// </summary>
    /// <returns><c>true</c> if anything changed.</returns>
    public bool Update(IssueEdit edit, Guid changedById, DateTimeOffset now)
    {
        var changes = new List<IssueHistory>();

        void Track(string field, string? oldValue, string? newValue)
        {
            if (oldValue != newValue)
                changes.Add(new IssueHistory
                {
                    Field = field, OldValue = oldValue, NewValue = newValue, ChangedById = changedById, ChangedAt = now,
                });
        }

        Track(nameof(Title), Title, edit.Title);
        Track(nameof(Description), Description, edit.Description);
        Track(nameof(Type), Type.ToString(), edit.Type.ToString());
        Track(nameof(Status), Status.ToString(), edit.Status.ToString());
        Track(nameof(Priority), Priority.ToString(), edit.Priority.ToString());
        Track(nameof(Assignee), Assignee?.DisplayName, edit.Assignee?.DisplayName);
        Track(nameof(DueDate), DueDate?.ToString("yyyy-MM-dd"), edit.DueDate?.ToString("yyyy-MM-dd"));
        Track(nameof(Labels), FormatLabels(Labels), FormatLabels(edit.Labels));

        if (changes.Count == 0)
            return false;

        Title = edit.Title;
        Description = edit.Description;
        Type = edit.Type;
        SetStatus(edit.Status, now);
        Priority = edit.Priority;
        Assignee = edit.Assignee;
        AssigneeId = edit.Assignee?.Id;
        DueDate = edit.DueDate;
        if (!Labels.Select(l => l.Id).ToHashSet().SetEquals(edit.Labels.Select(l => l.Id)))
        {
            Labels.Clear();
            foreach (var label in edit.Labels)
                Labels.Add(label);
        }

        foreach (var change in changes)
            History.Add(change);
        UpdatedAt = now;
        return true;
    }

    /// <summary>Moves the issue into <paramref name="status"/>, recording the status change.</summary>
    public void MoveTo(IssueStatus status, Guid changedById, DateTimeOffset now)
    {
        if (status == Status)
            return;

        History.Add(new IssueHistory
        {
            Field = nameof(Status), OldValue = Status.ToString(), NewValue = status.ToString(),
            ChangedById = changedById, ChangedAt = now,
        });
        SetStatus(status, now);
        UpdatedAt = now;
    }

    private void SetStatus(IssueStatus status, DateTimeOffset now)
    {
        if (status != Status)
            CompletedAt = status == IssueStatus.Done ? now : null;
        Status = status;
    }

    private static string? FormatLabels(IEnumerable<Label> labels)
    {
        var names = labels.Select(l => l.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return names.Count == 0 ? null : string.Join(", ", names);
    }
}

/// <summary>The full editable state of an issue, with references already resolved.</summary>
public sealed record IssueEdit(
    string Title,
    string? Description,
    IssueType Type,
    IssueStatus Status,
    IssuePriority Priority,
    User? Assignee,
    DateOnly? DueDate,
    IReadOnlyCollection<Label> Labels);
