using Pbar6.Core.Histories;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Commands.Running.Starting;

public sealed class FullWay(TryCommand preview, RehearseCommand rehearsal, RunStarter starter, TaskStorage storage, AssembledScript assembled, PlatformSettings settings, ICommandOutput output)
{
    private const int RecordsInSmallRun = 1_000;

    public async Task<int> Go(RunRequest request, CancellationToken cancellation)
    {
        await EnsureCanBegin(request, cancellation);
        if (await Do("1 of 4: try", preview, cancellation) is var tried && tried != ExitCode.Success) return Stop("try", tried);
        if (await Do("2 of 4: rehearse", rehearsal, cancellation) is var rehearsed && rehearsed != ExitCode.Success) return Stop("rehearse", rehearsed);

        var firstRecords = request.FirstRecords ?? RecordsInSmallRun;
        Announce($"3 of 4: a small run with the first {firstRecords:N0} records");
        var small = await starter.Start(request with { Name = request.Name is null ? null : $"{request.Name}-small", FirstRecords = firstRecords, KeepOldValues = false }, cancellation);
        if (small.ExitCode != ExitCode.Success) return Stop("the small run", small.ExitCode);
        if (small.Run is not { } smallRun) return ExitCode.Success;
        if (smallRun.IsWholeSource)
        {
            output.Show("There are no more records, so the small run has already done everything.");
            return ExitCode.Success;
        }
        if (settings.IsProduction)
        {
            output.Show("This is production, so the whole run waits for a person. Look at the result above and at some changed records. Then start everything with 'run'.");
            return ExitCode.NeedsDecision;
        }
        Announce("4 of 4: the whole run");
        return (await starter.Start(request with { FirstRecords = null }, cancellation)).ExitCode;
    }

    private async Task EnsureCanBegin(RunRequest request, CancellationToken cancellation)
    {
        if (request is { KeepOldValues: true, CostIsAccepted: false }) throw new UserDecisionNeededException($"See the cost first with 'run --{OldValueCost.KeepOption}'. Then add '--{OldValueCost.AcceptOption}' here.");
        await storage.Schema.EnsureReady(cancellation);
        if (await storage.Runs.FindNewest(assembled.Script.Name, cancellation) is { IsActive: true } active)
            throw new UserDecisionNeededException($"Run {active.Name} is still working. Help it with 'run', or wait until it has ended. '--full' begins from the start.");
    }

    private Task<int> Do(string title, ICommand command, CancellationToken cancellation)
    {
        Announce(title);
        return command.Execute(cancellation);
    }

    private void Announce(string title) => output.Show($"\n=== Step {title}");

    private int Stop(string step, int exitCode)
    {
        output.Show($"STOPPED after {step}, because it found a problem. Nothing after it was started.");
        return exitCode;
    }
}
