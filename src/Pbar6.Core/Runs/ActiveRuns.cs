using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed class ActiveRuns(IReadOnlyList<RunInfo> runs)
{
    public RunInfo? FindToHelp(RunRequest request) => (request.NamesRange, runs.Count) switch
    {
        (true, _) => FindSame(request.Window),
        (false, 0) => null,
        (false, 1) => runs[0],
        _ => throw SeveralRuns(runs),
    };

    public RunInfo? FindSame(TimeWindow window)
    {
        if (runs.FirstOrDefault(run => run.Window == window) is { } same) return same;
        EnsureFree(window);
        return null;
    }

    public void EnsureFree(TimeWindow window)
    {
        if (runs.FirstOrDefault(run => run.Window.Overlaps(window)) is { } other)
            throw new UserDecisionNeededException($"Run {other.Name} of this script is still working on {other.Window}, and that overlaps with {window}. Two runs never work on the same records. Wait until it has ended, or choose dates that don't overlap.");
    }

    public static UserDecisionNeededException SeveralRuns(IEnumerable<RunInfo> runs) => new($"""
        Several runs of this script could be meant. Choose one with --name:
        {string.Join('\n', runs.Select(run => $"  {run.Name}, {run.Window}"))}
        """);
}
