using System.Net;
using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class StandInApi(DocumentStore documents, IStandInFaults faults, string version = StandInApi.NewestVersion)
{
    public const string NewestVersion = "9.5.8";

    private const string AliasSuffix = "/_alias";
    private const string MappingSuffix = "/_mapping";
    private const string BlocksSuffix = "/_settings/index.blocks.*";
    private const string SearchSuffix = "/_search";
    private const string CountSuffix = "/_count";
    private const string RefreshSuffix = "/_refresh";
    private const string DocumentPart = "/_doc/";

    private readonly BulkEndpoint bulk = new(documents, faults);
    private readonly MultiGetEndpoint multiGet = new(documents);
    private readonly SearchEndpoint search = new(documents);

    public (HttpStatusCode Status, JsonObject Body) Answer(string path, string body)
    {
        var resource = path.Trim('/');
        if (resource.Length == 0) return (HttpStatusCode.OK, new JsonObject { ["version"] = new JsonObject { ["number"] = version } });
        if (resource == "_bulk") return (HttpStatusCode.OK, bulk.Execute(body));
        if (resource == "_mget") return (HttpStatusCode.OK, multiGet.Execute((JsonObject)JsonNode.Parse(body)!));
        if (resource.EndsWith(RefreshSuffix, StringComparison.Ordinal)) return Refresh(resource[..^RefreshSuffix.Length], body);
        if (resource.EndsWith(SearchSuffix, StringComparison.Ordinal)) return (HttpStatusCode.OK, search.Execute(resource[..^SearchSuffix.Length], (JsonObject)JsonNode.Parse(body)!));
        if (resource.EndsWith(AliasSuffix, StringComparison.Ordinal)) return DescribeAliases(resource[..^AliasSuffix.Length]);
        if (resource.EndsWith(MappingSuffix, StringComparison.Ordinal)) return DescribeMappings(resource[..^MappingSuffix.Length]);
        if (resource.EndsWith(BlocksSuffix, StringComparison.Ordinal)) return (HttpStatusCode.OK, DescribeBlocks(resource[..^BlocksSuffix.Length]));
        if (resource.EndsWith(CountSuffix, StringComparison.Ordinal)) return (HttpStatusCode.OK, search.Count(resource[..^CountSuffix.Length], body.Length == 0 ? null : JsonNode.Parse(body)!["query"]?.AsObject()));
        if (resource.Split(DocumentPart) is [var index, var id]) return DescribeDocument(index, id);
        return (HttpStatusCode.BadRequest, new JsonObject { ["error"] = $"The stand-in does not know {path}." });
    }

    private (HttpStatusCode, JsonObject) DescribeAliases(string names)
    {
        var aliasesByIndex = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var name in names.Split(','))
        {
            var found = name.Contains('*') ? [name] : documents.FindIndices(name);
            if (found.Count == 0) return (HttpStatusCode.NotFound, new JsonObject { ["error"] = $"alias [{name}] missing" });
            foreach (var (index, aliases) in found.SelectMany(documents.FindAliasesOf)) aliasesByIndex[index] = aliases;
        }
        return (HttpStatusCode.OK, DescribeIndices(aliasesByIndex));
    }

    private (HttpStatusCode, JsonObject) DescribeMappings(string names) =>
        (HttpStatusCode.OK, new JsonObject(names.Split(',').SelectMany(documents.FindIndices).Distinct().Select(index => KeyValuePair.Create(index, (JsonNode?)new JsonObject { ["mappings"] = documents.DescribeMapping(index) }))));

    private JsonObject DescribeBlocks(string names) =>
        new(names.Split(',').SelectMany(documents.FindIndices).Distinct().Select(index => KeyValuePair.Create(index, (JsonNode?)new JsonObject { ["settings"] = documents.IsReadOnly(index) ? new JsonObject { ["index"] = new JsonObject { ["blocks"] = new JsonObject { ["write"] = "true" } } } : [] })));

    private (HttpStatusCode, JsonObject) Refresh(string name, string body)
    {
        if (body.Length > 0) return (HttpStatusCode.BadRequest, new JsonObject { ["error"] = "a refresh does not support having a body" });
        return documents.FindIndices(name).Count == 0 ? (HttpStatusCode.NotFound, new JsonObject { ["error"] = $"no such index [{name}]" }) : (HttpStatusCode.OK, new JsonObject());
    }

    private static JsonObject DescribeIndices(IReadOnlyDictionary<string, IReadOnlyList<string>> aliasesByIndex) =>
        new(aliasesByIndex.Select(index => KeyValuePair.Create(index.Key, (JsonNode?)new JsonObject { ["aliases"] = new JsonObject(index.Value.Select(alias => KeyValuePair.Create(alias, (JsonNode?)new JsonObject()))) })));

    private (HttpStatusCode, JsonObject) DescribeDocument(string aliasOrIndex, string id)
    {
        var document = documents.FindIndices(aliasOrIndex).Select(index => documents.Find(index, id)).FirstOrDefault(found => found is not null);
        return document is null ? (HttpStatusCode.NotFound, new JsonObject { ["found"] = false }) : (HttpStatusCode.OK, new JsonObject { ["found"] = true, ["_source"] = document.Source.DeepClone() });
    }
}
