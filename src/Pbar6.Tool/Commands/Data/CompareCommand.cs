using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Reindexing;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Tool.Commands.Data;

public sealed class CompareCommand(PlatformConnections connections, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly TimeSpan TimeForWritesToArrive = TimeSpan.FromSeconds(5);

    public static string Name => "compare";

    public static string Description => "Makes a new index equal to the old one: pbar6 compare OLD NEW --index orders";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var (oldIndex, newIndex) = (arguments.RequireWord(0, "the old index"), arguments.RequireWord(1, "the new index"));
        var name = arguments.Require("index");
        var settings = connections.FindIndex(name);
        var idField = settings.IdField ?? throw new UserDecisionNeededException($"The index '{name}' needs an 'idField' in the settings.");
        var index = connections.ConnectIndex(name);
        var result = await new IndexComparison(index.Client, index.Schemas, new SortField(idField, !settings.IdIsText), TimeForWritesToArrive).CompareAndRepair(oldIndex, newIndex, cancellation);
        output.Show(result.AreEqual ? $"EQUAL: {result.Documents:N0} documents, {result.Repaired:N0} repaired" : $"NOT EQUAL after {result.Repaired:N0} repairs");
        return result.AreEqual ? ExitCode.Success : ExitCode.Problem;
    }
}
