using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Tool.Commands.Data;

public sealed class IndexesCommand(PlatformConnections connections, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const int DefaultDocuments = 100;
    private const int MostDocuments = 10_000;
    private const string InIndexOrder = "_doc";

    public static string Name => "indexes";

    public static string Description => "Shows the real indices behind a name, and if their documents are where the settings say: pbar indexes orders. Options: --documents NUMBER looks at more than 100 in each index";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var name = arguments.RequireWord(0, "the name of an index in the settings");
        var index = connections.ConnectIndex(name);
        var homes = connections.ConnectHomes(name);
        var family = await index.Family.ReadNow(cancellation);
        var documentsPerIndex = Math.Clamp(arguments.FindNumber("documents") ?? DefaultDocuments, 1, MostDocuments);
        var everythingFits = true;
        foreach (var readable in family.Readable)
        {
            var remarks = new List<string> { "readable" };
            if (family.NextByCurrent.TryGetValue(readable, out var next)) remarks.Add($"will be replaced by {next}");
            if (!index.Schemas.Knows(readable)) remarks.Add($"WRONG: {index.Schemas.DescribeUnknownVersion(readable)}");
            else if (homes is not null) remarks.Add(await CompareHomes(index, homes, readable, documentsPerIndex, cancellation));
            everythingFits &= !remarks.Any(remark => remark.StartsWith("WRONG", StringComparison.Ordinal));
            output.Show($"  {readable,-40} {string.Join(", ", remarks)}");
        }
        foreach (var replaced in family.Replaced) output.Show($"  {replaced,-40} replaced, not readable any more");
        return everythingFits ? ExitCode.Success : ExitCode.Problem;
    }

    private static async Task<string> CompareHomes(ElasticsearchIndex index, DocumentHomeFinder homes, string readable, int documentsPerIndex, CancellationToken cancellation)
    {
        var answer = await index.Client.Post($"{readable}/_search", new JsonObject { ["size"] = documentsPerIndex, ["query"] = new JsonObject { ["match_all"] = new JsonObject() }, ["sort"] = new JsonArray(new JsonObject { [InIndexOrder] = "asc" }) }, cancellation);
        var documents = answer["hits"]!["hits"]!.AsArray().Select(hit => (Id: hit!["_id"]!.GetValue<string>(), Fields: index.Schemas.ToCommonNames(readable, (JsonObject)hit["_source"]!.DeepClone()))).ToList();
        var strangers = documents.Select(document => DescribeOtherHome(homes, document.Fields, index.Schemas.FindVersion(readable), readable) is { } other ? $"document {document.Id}: {other}" : null).OfType<string>().ToList();
        if (documents.Count == 0) return "empty";
        return strangers.Count == 0 ? $"{documents.Count} of {documents.Count} documents belong here" : $"WRONG: {strangers.Count} of {documents.Count} documents do not belong here by the settings. For example {strangers[0]}";
    }

    private static string? DescribeOtherHome(DocumentHomeFinder homes, JsonObject document, string? version, string actual)
    {
        var (home, problem) = homes.Find(document);
        return home is null ? problem : home.NameFor(version) == actual ? null : $"the settings say {home.NameFor(version)}";
    }
}
