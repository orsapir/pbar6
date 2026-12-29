using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed record RunInfo(long Id, string Name, string ScriptName, string ScriptVersion, RunPhase Phase, RunState State, string? Reason, string FormatProfile, long RecordCount, KeyRange Scope, string? Structure, TimeWindow Window, bool KeepsOldValues, bool MayDelete)
{
    public bool IsActive => State is RunState.Running or RunState.ChangingVersion;

    public bool IsWholeSource => Scope == KeyRange.Everything;

    public bool AcceptsWorkFrom(string scriptVersion) => State == RunState.Running && ScriptVersion == scriptVersion;
}
