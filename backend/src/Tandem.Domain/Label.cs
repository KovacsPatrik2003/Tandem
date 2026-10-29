using System.Text.RegularExpressions;

namespace Tandem.Domain;

public partial class Label
{
    public const int NameMaxLength = 50;

    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public string Name { get; set; } = "";

    /// <summary>Hex color, e.g. <c>#22c55e</c>.</summary>
    public string Color { get; set; } = "#64748b";

    public ICollection<Issue> Issues { get; set; } = [];

    public static bool IsValidColor(string color) => ColorPattern().IsMatch(color);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColorPattern();
}
