using System.Text.RegularExpressions;

namespace Tandem.Domain;

public partial class Project
{
    public const int KeyMaxLength = 10;
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    /// <summary>Short upper-case prefix of issue keys, e.g. <c>TAN</c> in <c>TAN-12</c>.</summary>
    public string Key { get; set; } = "";

    public string Name { get; set; } = "";
    public string? Description { get; set; }

    /// <summary>Number the next created issue receives. Only incremented atomically in the database.</summary>
    public int NextIssueNumber { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Issue> Issues { get; set; } = [];
    public ICollection<Label> Labels { get; set; } = [];

    public static bool IsValidKey(string key) => KeyPattern().IsMatch(key);

    [GeneratedRegex("^[A-Z][A-Z0-9]{1,9}$")]
    private static partial Regex KeyPattern();
}
