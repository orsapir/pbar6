namespace Pbar6.Hermetic.Storage.Tables;

public sealed record DifferenceRule(string Verdict, string Reason, string? ApprovedBy)
{
    public const string HarmlessVerdict = "harmless";

    public bool HidesDifferences => ApprovedBy is not null && Verdict == HarmlessVerdict;
}
