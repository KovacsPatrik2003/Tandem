namespace Tandem.Domain;

public class Comment
{
    public const int BodyMaxLength = 20_000;

    public int Id { get; set; }
    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public Guid AuthorId { get; set; }
    public User Author { get; set; } = null!;

    /// <summary>Markdown.</summary>
    public string Body { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}
