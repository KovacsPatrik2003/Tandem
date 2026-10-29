using Tandem.Domain;

namespace Tandem.Tests.Domain;

public sealed class BoardColumnTests
{
    private static List<Issue> Column(int count) =>
        Enumerable.Range(0, count).Select(i => new Issue { Number = i + 1, Rank = i }).ToList();

    private static int[] Order(IEnumerable<Issue> issues) => issues.OrderBy(i => i.Rank).Select(i => i.Number).ToArray();

    [Fact]
    public void Moving_within_a_column_reorders_densely()
    {
        var column = Column(4);

        BoardColumn.Place(column, column[3], 1);

        Assert.Equal([1, 4, 2, 3], Order(column));
        Assert.Equal([0, 1, 2, 3], column.OrderBy(i => i.Rank).Select(i => i.Rank));
    }

    [Fact]
    public void Inserting_from_another_column_clamps_the_position()
    {
        var column = Column(2);
        var incoming = new Issue { Number = 99, Rank = 7 };

        var changed = BoardColumn.Place(column, incoming, 50);

        Assert.Equal([1, 2, 99], Order(column.Append(incoming)));
        Assert.Equal([incoming], changed);
    }
}
