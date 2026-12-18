using Pbar6.Core.Execution;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunCommand(ReflowEngine engine, RunFinder finder, ProductionGate gate, RunWorker worker, CommandArguments arguments) : INamedCommand
{
    public static string Name => "run";

    public static string Description => "Starts a run, or helps with the active one. Options: --name, --new, --first NUMBER for a small run";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var request = new RunRequest(finder.RunName, arguments.Has("new"), arguments.FindNumber("first"));
        await gate.EnsureMayStart(request, cancellation);
        var run = await engine.OpenOrJoin(request, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
