namespace Pbar6.Core.Checking;

public sealed record Difference(string Target, string RecordId, string Subject, string Stored, string Expected)
{
    public const string WholeRecord = "the record";

    public override string ToString() => $"{Target}: {Subject} is {Stored}, expected {Expected}";
}
