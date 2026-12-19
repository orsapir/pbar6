namespace Pbar6.Sql.Tables.Slices;

public sealed class SliceKeys(TimePosition? after, TimePosition[] positions, TimePositionOrder order)
{
    public int Count => positions.Length;

    public TimePosition[] Positions => positions;

    public bool StartsBefore(TimePosition? position) => after is null || (position is not null && order.Compare(after, position) <= 0);

    public IReadOnlyList<TimePosition> Take(TimePosition? afterPosition, TimePosition? upTo, int count)
    {
        var start = afterPosition is null ? 0 : FindFirstAfter(afterPosition);
        var page = new List<TimePosition>();
        for (var index = start; index < positions.Length && page.Count < count && (upTo is null || order.Compare(positions[index], upTo) <= 0); index++) page.Add(positions[index]);
        return page;
    }

    private int FindFirstAfter(TimePosition position)
    {
        var found = Array.BinarySearch(positions, position, order);
        return found >= 0 ? found + 1 : ~found;
    }
}
