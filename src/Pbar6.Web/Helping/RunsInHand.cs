using System.Collections.Concurrent;
using Pbar6.Core.Runs;
using Pbar6.Web.Monitoring.Views;

namespace Pbar6.Web.Helping;

public sealed class RunsInHand(Func<string, string?> findVersion)
{
    private readonly ConcurrentDictionary<(string Place, long Id), bool> held = [];

    public RunView? Take(string place, IEnumerable<RunView> newest, bool onlyWithoutHelp) => newest
        .Where(run => run.State == RunState.Running && findVersion(run.Script) == run.Version && (!onlyWithoutHelp || run.LiveProcesses == 0))
        .OrderBy(run => run.LiveProcesses)
        .FirstOrDefault(run => held.TryAdd((place, run.Id), true));

    public void Release(string place, RunView run) => held.TryRemove((place, run.Id), out _);
}
