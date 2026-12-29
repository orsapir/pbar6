using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;

namespace Pbar6.Sql.Storage.Runs;

public sealed record SavedRun(string Name, string Script, string Version, RunPhase Phase, string Formats, long Records, string? UpTo, string? Structure, long? From, long? Until, bool KeepsOldValues, bool MayDelete)
{
    public static string Write(RunInfo run) => JsonSerializer.Serialize(new SavedRun(
        run.Name, run.ScriptName, run.ScriptVersion, run.Phase, run.FormatProfile, run.RecordCount, run.Scope.UpToId, run.Structure,
        run.Window.From?.ToUnixTimeMilliseconds(), run.Window.Until?.ToUnixTimeMilliseconds(), run.KeepsOldValues, run.MayDelete));

    public static RunInfo Read(long id, string state, string body, string? reason)
    {
        var saved = JsonSerializer.Deserialize<SavedRun>(body)!;
        return new RunInfo(
            id, saved.Name, saved.Script, saved.Version, saved.Phase, Enum.Parse<RunState>(state), reason, saved.Formats, saved.Records, new KeyRange(null, saved.UpTo), saved.Structure,
            TimeWindow.FromMilliseconds(saved.From, saved.Until), saved.KeepsOldValues, saved.MayDelete);
    }
}
