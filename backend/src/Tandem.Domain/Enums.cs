namespace Tandem.Domain;

public enum IssueType
{
    Task,
    Bug,
    Story,
}

/// <summary>Board columns, in display order.</summary>
public enum IssueStatus
{
    Backlog,
    Todo,
    InProgress,
    Review,
    Done,
}

public enum IssuePriority
{
    Low,
    Medium,
    High,
    Critical,
}
