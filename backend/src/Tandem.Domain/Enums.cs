namespace Tandem.Domain;

public enum IssueType
{
    Task,
    Bug,
    Story,
}

/// <summary>Workflow statuses, in display order.</summary>
public enum IssueStatus
{
    Backlog,
    Todo,
    InProgress,
    CodeReview,
    Done,
}

public enum IssuePriority
{
    Low,
    Medium,
    High,
    Critical,
}

/// <summary>A user's default theme; <c>System</c> follows the operating system.</summary>
public enum ThemePreference
{
    System,
    Light,
    Dark,
}
