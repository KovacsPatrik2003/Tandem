namespace Tandem.Domain;

/// <summary>Audit entry: who changed which field of an issue, when, from what to what.</summary>
public class IssueHistory
{
    public long Id { get; set; }
    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public Guid ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;

    public DateTimeOffset ChangedAt { get; set; }

    public string Field { get; set; } = "";

    /// <summary>Human-readable value (names instead of ids), <c>null</c> when empty.</summary>
    public string? OldValue { get; set; }

    public string? NewValue { get; set; }
}
