using System.Globalization;

namespace Pbar6.Sql.Tables.Slices;

public sealed class TimePositionOrder(bool idsAreNumbers) : IComparer<TimePosition>
{
    public int Compare(TimePosition? left, TimePosition? right)
    {
        var byMinute = left!.Minute.CompareTo(right!.Minute);
        return byMinute != 0 ? byMinute : CompareIds(left.Id, right.Id);
    }

    public bool IsInside(TimePosition position, TimePosition? after, TimePosition? upTo) => (after is null || Compare(position, after) > 0) && (upTo is null || Compare(position, upTo) <= 0);

    private int CompareIds(string left, string right) => idsAreNumbers && left.Length > 0 && right.Length > 0
        ? long.Parse(left, CultureInfo.InvariantCulture).CompareTo(long.Parse(right, CultureInfo.InvariantCulture))
        : string.CompareOrdinal(left, right);
}
