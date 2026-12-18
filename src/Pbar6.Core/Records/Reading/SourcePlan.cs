namespace Pbar6.Core.Records.Reading;

public sealed record SourcePlan(IReadOnlyList<KeyRange> Ranges, long RecordCount)
{
    public void EnsureCovers(KeyRange scope)
    {
        if (Ranges.Count == 0 || Ranges[0].AfterId != scope.AfterId || Ranges[^1].UpToId != scope.UpToId)
            throw new InvalidOperationException("The plan does not cover everything that the run should do.");

        foreach (var (previous, next) in Ranges.Zip(Ranges.Skip(1)))
            if (next.AfterId is null || next.AfterId != previous.UpToId)
                throw new InvalidOperationException($"The plan has a gap or an overlap after {previous.UpToId}.");
    }
}
