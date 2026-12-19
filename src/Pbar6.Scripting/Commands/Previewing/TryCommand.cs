using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Previewing;

public sealed class TryCommand(AssembledScript assembled, FieldInspector fields, ExecutionSettings settings, RunFinder finder, TaskStorage storage, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const int DefaultRecords = 5;
    private const int MostFailedRecords = 100;

    public static string Name => "try";

    public static string Description => "Shows some records before and after, and writes nothing. Options: --records, --id, --failed";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        await fields.EnsureUsable(cancellation);
        var records = await ReadRecords(cancellation);
        var wishes = (await assembled.Script.Computation.Compute(records, cancellation)).ToDictionary(wish => wish.Id);
        foreach (var record in records)
        {
            output.Show($"record {record.Id}");
            await Show(wishes[record.Id], cancellation);
        }
        output.Show("Nothing was written.");
        return ExitCode.Success;
    }

    private async Task<IReadOnlyList<SourceRecord>> ReadRecords(CancellationToken cancellation)
    {
        if (arguments.FindAll("id") is { Count: > 0 } ids) return await assembled.Script.Source.ReadByIds(ids, cancellation);
        return arguments.Has("failed")
            ? await ReadFailedRecords(cancellation)
            : await assembled.Script.Source.ReadNext(KeyRange.Everything, settings.LimitFor(arguments.FindNumber("records") ?? DefaultRecords), cancellation);
    }

    private async Task<IReadOnlyList<SourceRecord>> ReadFailedRecords(CancellationToken cancellation)
    {
        var report = await storage.Reports.Create((await finder.Find(cancellation)).Id, cancellation);
        var ids = report.FirstItems.Where(item => item.State == AttentionState.Open).Select(item => item.RecordId).Take(MostFailedRecords).ToList();
        return await assembled.Script.Source.ReadByIds(ids, cancellation);
    }

    private async Task Show(Wish wish, CancellationToken cancellation)
    {
        switch (wish)
        {
            case FailedRecord failed:
                output.Show($"  cannot be done: {failed.Reason}");
                break;
            case WantedRecord wanted:
                foreach (var target in assembled.Script.Targets) await ShowTarget(target, wanted, cancellation);
                break;
            default:
                output.Show("  filtered by the script");
                break;
        }
    }

    private async Task ShowTarget(IRecordTarget target, WantedRecord wanted, CancellationToken cancellation)
    {
        var stored = (await target.ReadByIds([wanted.Id], FieldSelection.WholeRecord, cancellation)).GetValueOrDefault(wanted.Id);
        if (stored is null) output.Show($"  {target.Name}: the record is not there");
        foreach (var (name, value) in wanted.FieldsByTarget[target.Name])
            output.Show($"  {target.Name}: {name}  {stored?.Fields[name]?.ToJsonString() ?? "empty"} -> {value?.ToJsonString() ?? "empty"}");
    }
}
