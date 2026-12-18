using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs.Progress;

public sealed record Chunk(long RunId, long Number, RunPhase Phase, KeyRange Range, string? ReachedId, IReadOnlyList<string>? OnlyIds, long LeaseNumber, string ScriptVersion)
{
    public KeyRange RemainingRange => Range with { AfterId = ReachedId ?? Range.AfterId };

    public IEnumerable<string> RemainingOnlyIds => ReachedId is null ? OnlyIds ?? [] : (OnlyIds ?? []).SkipWhile(id => id != ReachedId).Skip(1);
}
