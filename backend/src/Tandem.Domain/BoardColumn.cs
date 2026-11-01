namespace Tandem.Domain;

public static class BoardColumn
{
    /// <summary>How long a Done issue stays on the board after it was completed.</summary>
    public static readonly TimeSpan DoneRetention = TimeSpan.FromDays(14);

    /// <summary>
    /// Inserts <paramref name="issue"/> at <paramref name="position"/> into a column (given in rank order,
    /// may or may not already contain the issue) and renumbers every rank in the column densely from 0.
    /// </summary>
    /// <returns>The issues whose rank changed.</returns>
    public static IReadOnlyList<Issue> Place(IReadOnlyList<Issue> column, Issue issue, int position)
    {
        var ordered = column.Where(i => i != issue).ToList();
        ordered.Insert(Math.Clamp(position, 0, ordered.Count), issue);

        var changed = new List<Issue>();
        for (var rank = 0; rank < ordered.Count; rank++)
        {
            if (ordered[rank].Rank == rank && ordered[rank] != issue)
                continue;
            ordered[rank].Rank = rank;
            changed.Add(ordered[rank]);
        }

        return changed;
    }
}
