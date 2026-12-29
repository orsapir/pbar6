using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Reindexing.Comparing;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Tool.Commands.Data;

public sealed class CompareCommand(PlatformConnections connections, ComparisonPrinter printer, CommandArguments arguments) : INamedCommand
{
    private const string RepairOption = "repair";

    private static readonly TimeSpan TimeForWritesToArrive = TimeSpan.FromSeconds(5);

    public static string Name => "compare";

    public static string Description => $"Shows what differs between the old and the new index: pbar compare OLD NEW --index orders. --{RepairOption} copies every document that differs from OLD to NEW, which can't be undone. It never deletes: only --{DeletePermission.Option} also deletes the documents that OLD does not have";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => arguments.Has(RepairOption);

    public static bool MayDelete(CommandArguments arguments) => arguments.Has(RepairOption) && arguments.Has(DeletePermission.Option);

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var (oldIndex, newIndex) = (arguments.RequireWord(0, "the old index"), arguments.RequireWord(1, "the new index"));
        var name = arguments.Require("index");
        var settings = connections.FindIndex(name);
        var idField = settings.IdField ?? throw new UserDecisionNeededException($"The index '{name}' needs an 'idField' in the settings.");
        var index = connections.ConnectIndex(name);
        var comparison = new IndexComparison(index.Client, index.Schemas, new SortField(idField, !settings.IdIsText), TimeForWritesToArrive);
        var guard = new RepairGuard(index.Family);
        return arguments.Has(RepairOption)
            ? await Repair(index, comparison, guard, oldIndex, newIndex, DescribeRepair(oldIndex, newIndex, name), cancellation)
            : await Compare(comparison, guard, oldIndex, newIndex, DescribeRepair(oldIndex, newIndex, name), cancellation);
    }

    private static string DescribeRepair(string oldIndex, string newIndex, string name) => $"pbar compare {oldIndex} {newIndex} --index {name}{DescribePlace()} --{RepairOption}";

    private static string DescribePlace() => Environment.GetEnvironmentVariable(SettingsFiles.PlaceVariable) is { } place ? $" --on {place}" : "";

    private async Task<int> Compare(IndexComparison comparison, RepairGuard guard, string oldIndex, string newIndex, string repairCommand, CancellationToken cancellation)
    {
        var result = await comparison.Compare(oldIndex, newIndex, cancellation);
        printer.Print(result, oldIndex, newIndex);
        if (result.AreEqual) return ExitCode.Success;
        printer.PrintNextStep(await guard.FindObjection(oldIndex, newIndex, cancellation), repairCommand, newIndex);
        return ExitCode.Problem;
    }

    private async Task<int> Repair(ElasticsearchIndex index, IndexComparison comparison, RepairGuard guard, string oldIndex, string newIndex, string repairCommand, CancellationToken cancellation)
    {
        var result = await new IndexRepair(comparison, new CurrentDocumentCopier(index.Client, index.Family, index.Schemas), guard).Repair(oldIndex, newIndex, arguments.Has(DeletePermission.Option), cancellation);
        printer.Print(result, newIndex, repairCommand);
        return result.AreEqual ? ExitCode.Success : result.IsDone ? ExitCode.NeedsDecision : ExitCode.Problem;
    }
}
