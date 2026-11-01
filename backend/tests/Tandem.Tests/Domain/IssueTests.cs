using Tandem.Domain;

namespace Tandem.Tests.Domain;

public sealed class IssueTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Issue NewIssue() => new()
    {
        Title = "Old title",
        Type = IssueType.Task,
        Status = IssueStatus.Todo,
        Priority = IssuePriority.Medium,
    };

    private static IssueEdit EditOf(Issue issue) => new(
        issue.Title, issue.Description, issue.Type, issue.Status, issue.Priority, issue.Assignee, issue.DueDate,
        issue.Labels.ToList());

    [Fact]
    public void Update_without_changes_records_nothing()
    {
        var issue = NewIssue();

        var changed = issue.Update(EditOf(issue), UserId, Now);

        Assert.False(changed);
        Assert.Empty(issue.History);
    }

    [Fact]
    public void Update_records_one_entry_per_changed_field_with_readable_values()
    {
        var issue = NewIssue();
        var bob = new User { Id = Guid.NewGuid(), DisplayName = "Bob" };
        var bug = new Label { Id = 1, Name = "bug" };
        var ui = new Label { Id = 2, Name = "UI" };

        var changed = issue.Update(
            EditOf(issue) with { Title = "New title", Assignee = bob, Labels = [ui, bug] }, UserId, Now);

        Assert.True(changed);
        Assert.Equal("New title", issue.Title);
        Assert.Equal(bob.Id, issue.AssigneeId);
        Assert.Equal(Now, issue.UpdatedAt);
        Assert.Collection(issue.History.OrderBy(h => h.Field),
            h => Assert.Equal(("Assignee", null, "Bob"), (h.Field, h.OldValue, h.NewValue)),
            h => Assert.Equal(("Labels", null, "bug, UI"), (h.Field, h.OldValue, h.NewValue)),
            h => Assert.Equal(("Title", "Old title", "New title"), (h.Field, h.OldValue, h.NewValue)));
        Assert.All(issue.History, h => Assert.Equal((UserId, Now), (h.ChangedById, h.ChangedAt)));
    }

    [Fact]
    public void MoveTo_records_status_change_only_when_status_differs()
    {
        var issue = NewIssue();

        issue.MoveTo(IssueStatus.Todo, UserId, Now);
        Assert.Empty(issue.History);

        issue.MoveTo(IssueStatus.Done, UserId, Now);
        var entry = Assert.Single(issue.History);
        Assert.Equal(("Status", "Todo", "Done"), (entry.Field, entry.OldValue, entry.NewValue));
        Assert.Equal(IssueStatus.Done, issue.Status);
    }

    [Fact]
    public void MoveTo_stamps_CompletedAt_on_entering_Done_and_clears_it_on_leaving()
    {
        var issue = NewIssue();

        issue.MoveTo(IssueStatus.Done, UserId, Now);
        Assert.Equal(Now, issue.CompletedAt);

        issue.MoveTo(IssueStatus.InProgress, UserId, Now.AddHours(1));
        Assert.Null(issue.CompletedAt);
    }

    [Fact]
    public void Update_stamps_CompletedAt_only_when_the_status_changes()
    {
        var issue = NewIssue();

        issue.Update(EditOf(issue) with { Status = IssueStatus.Done }, UserId, Now);
        Assert.Equal(Now, issue.CompletedAt);

        issue.Update(EditOf(issue) with { Title = "Renamed" }, UserId, Now.AddDays(1));
        Assert.Equal(Now, issue.CompletedAt);
    }

    [Theory]
    [InlineData("TAN", true)]
    [InlineData("AB12", true)]
    [InlineData("tan", false)]
    [InlineData("T", false)]
    [InlineData("1AB", false)]
    [InlineData("ABCDEFGHIJK", false)]
    public void Project_key_format(string key, bool valid) => Assert.Equal(valid, Project.IsValidKey(key));
}
