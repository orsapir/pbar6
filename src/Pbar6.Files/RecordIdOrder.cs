using Pbar6.Core.Records.Reading;

namespace Pbar6.Files;

public sealed class RecordIdOrder : IComparer<SourceRecord>
{
    public static readonly RecordIdOrder Instance = new();

    public int Compare(SourceRecord? left, SourceRecord? right) => CompareIds(left!.Id, right!.Id);

    public static int CompareIds(string left, string right) =>
        long.TryParse(left, out var leftNumber) && long.TryParse(right, out var rightNumber) ? leftNumber.CompareTo(rightNumber) : string.CompareOrdinal(left, right);
}
