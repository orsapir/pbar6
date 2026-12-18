namespace Pbar6.Hermetic.Checking;

public sealed record FoundDifference(string Step, string RecordId, string Field, string Pattern, string Left, string Right)
{
    public const string WholeRecord = "the record";
}
