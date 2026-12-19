using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Monitoring;

namespace Pbar6.Web.Monitoring.Views;

public sealed record RunView(
    long Id, string Name, string ScriptName, string Script, string? Variant, string Version, RunState State, RunPhase Phase, string? Reason, long Records, bool IsWhole, bool KeepsOldValues, DateTimeOffset? From, DateTimeOffset? Until, DateTimeOffset StartedAt, DateTimeOffset? LastChunkAt,
    ProgressView Work, ProgressView SecondPass, ProgressView Undo, long Removed, long OpenItems, int LiveProcesses)
{
    public static RunView Describe(RunOverview overview)
    {
        var run = overview.Run;
        var name = RunningScript.Parse(run.ScriptName);
        return new RunView(
            run.Id, run.Name, run.ScriptName, name.Script, name.Variant, run.ScriptVersion, run.State, run.Phase, run.Reason, run.RecordCount, run.IsWholeSource, run.KeepsOldValues, run.Window.From, run.Window.Until, overview.StartedAt, overview.LastChunkAt,
            Count(overview, RunPhase.Work), Count(overview, RunPhase.SecondPass), Count(overview, RunPhase.Undo), overview.CountsByPhase.Values.Sum(counts => counts.Removed), overview.OpenItems, overview.LiveProcesses);
    }

    private static ProgressView Count(RunOverview overview, RunPhase phase) => overview.CountsByPhase.GetValueOrDefault(phase) is { } counts
        ? new ProgressView(counts.Read, counts.Written, counts.AlreadyRight, counts.Filtered, counts.Missing, counts.GoneFromSource, counts.PutAside, counts.Removed)
        : new ProgressView(0, 0, 0, 0, 0, 0, 0, 0);
}
