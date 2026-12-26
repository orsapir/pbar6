using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Running.Starting;

public sealed class RunStarter(ReflowEngine engine, ProductionGate gate, RunWorker worker, DeployAdvice advice, ICommandOutput output)
{
    public async Task<StartResult> Start(RunRequest request, CancellationToken cancellation)
    {
        await gate.EnsureMayStart(request, cancellation);
        try
        {
            var run = await engine.OpenOrJoin(request, cancellation);
            advice.ShowAtStart(run);
            return new StartResult(await worker.WorkAndReport(run.Id, cancellation), run);
        }
        catch (NoRecordsInDatesException nothingToDo)
        {
            output.Show(nothingToDo.Message);
            return new StartResult(ExitCode.Success, null);
        }
    }
}
