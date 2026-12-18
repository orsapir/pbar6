namespace Pbar6.Core.Runs.Progress;

public sealed record RecordCounts(
    long Read = 0,
    long Written = 0,
    long AlreadyRight = 0,
    long Filtered = 0,
    long Missing = 0,
    long GoneFromSource = 0,
    long PutAside = 0,
    long Removed = 0)
{
    public static readonly RecordCounts None = new();

    public bool EveryRecordHasOneOutcome => Read == Written + AlreadyRight + Filtered + Missing + GoneFromSource + PutAside;

    public static RecordCounts operator +(RecordCounts left, RecordCounts right) => new(
        left.Read + right.Read,
        left.Written + right.Written,
        left.AlreadyRight + right.AlreadyRight,
        left.Filtered + right.Filtered,
        left.Missing + right.Missing,
        left.GoneFromSource + right.GoneFromSource,
        left.PutAside + right.PutAside,
        left.Removed + right.Removed);
}
