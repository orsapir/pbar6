using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution.Workers;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution;

public sealed class ReflowEngine(AssembledScript assembled, RunOpener opener, IRunRepository runs, IAnswerMemory answers, IServiceScopeFactory scopes)
{
    public Task<RunInfo> OpenOrJoin(RunRequest request, CancellationToken cancellation) => opener.OpenOrJoin(request, cancellation);

    public async Task<RunInfo> WorkOn(RunInfo run, CancellationToken cancellation)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentRun>().Open(run, RememberAnswers(run));
        await scope.ServiceProvider.GetRequiredService<WorkerProcess>().WorkUntilRunEnds(cancellation);
        return await runs.Get(run.Id, CancellationToken.None);
    }

    private ReflowScript RememberAnswers(RunInfo run) =>
        assembled.Script.Computation is IComputationWithMemory forgetful ? assembled.Script with { Computation = forgetful.RememberAnswersOf(run.Id, answers) } : assembled.Script;
}
