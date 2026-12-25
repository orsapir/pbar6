using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Endpoints;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;
using Pbar6.Oracle;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Sources;

public static class OldVersionTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the version of a search server decides which options are used", VersionDecidesOptions),
        new("an old Elasticsearch gets no option that it does not know", OldServerGetsOnlyKnownOptions),
        new("no request to a search server names a charset, because an old one refuses it", RequestsNameNoCharset),
        new("the version of Oracle is understood, however many parts it has", OracleVersionIsUnderstood),
        new("the Oracle statements use no syntax that 11g does not know", OracleSyntaxIsOld),
    ];

    private static Task VersionDecidesOptions()
    {
        Expect.Equal((true, true), Describe("9.5.8", null), "newest version: supported, alias option");
        Expect.Equal((true, true), Describe("7.10.2", null), "7.10: supported, alias option");
        Expect.Equal((true, false), Describe("7.4.0", null), "7.4: supported, alias option");
        Expect.Equal((false, false), Describe("6.8.23", null), "6.8: supported, alias option");
        Expect.Equal((true, true), Describe("2.11.0", "opensearch"), "OpenSearch: supported, alias option");
        return Task.CompletedTask;
    }

    private static (bool IsSupported, bool CanRequireAlias) Describe(string version, string? distribution)
    {
        var features = ServerFeatures.Read(new JsonObject { ["version"] = new JsonObject { ["number"] = version, ["distribution"] = distribution } });
        return (features.IsSupported, features.CanRequireAlias);
    }

    private static async Task OldServerGetsOnlyKnownOptions()
    {
        foreach (var (version, expected) in new[] { ("7.4.0", false), ("9.5.8", true) })
        {
            var documents = new DocumentStore();
            documents.CreateIndex("orders-1", "read-orders");
            var client = new ElasticsearchClient(new HttpClient(new StandInMessageHandler(new StandInApi(documents, new NoFaults(), version))) { BaseAddress = new Uri("http://stand-in/") });
            var family = await new IndexFamilyReader(client, "read-orders", IndexNaming.Unknown).ReadNow(CancellationToken.None);
            var found = await new SamePlaceForAll(client, "read-orders", null).Find([], family, CancellationToken.None);
            var request = new BulkRequest(IndexSchemas.AllTheSame);
            request.Add("1", [], found.Place!);
            Expect.Equal(expected, request.Body.Contains("require_alias"), $"alias option for {version}");
        }
    }

    private static async Task RequestsNameNoCharset()
    {
        var kinds = new List<string>();
        var client = new ElasticsearchClient(new HttpClient(new AnsweringHandler(request =>
        {
            kinds.Add($"{request.Content?.Headers.ContentType} {request.Content?.ReadAsStringAsync().Result}");
            return "{}";
        })) { BaseAddress = new Uri("http://stand-in/") });
        await client.PostBulk("{\"note\":\"שלום\"}\n", CancellationToken.None);
        await client.Post("read-orders/_search", new JsonObject { ["size"] = 1 }, CancellationToken.None);
        Expect.Equal("application/x-ndjson {\"note\":\"שלום\"}\n|application/json {\"size\":1}", string.Join('|', kinds), "kind and body of the requests");
    }

    private static Task OracleVersionIsUnderstood()
    {
        foreach (var (version, expected) in new[] { ("23.0.0.0.0", 23), ("19.0.0.0.0", 19), ("11.2.0.4.0", 11), ("18.0.0.0.0", 18), ("strange", 0) })
            Expect.Equal(expected, OracleType.ReadMainNumber(version), $"main number of {version}");
        return Task.CompletedTask;
    }

    private static Task OracleSyntaxIsOld()
    {
        var dialect = new OracleDialect();
        var limited = dialect.LimitRows("select ID from T order by ID", 5);
        Expect.That(limited.Contains("rownum") && !limited.Contains("fetch first"), $"a limit that 11g knows, but it is {limited}");
        return Task.CompletedTask;
    }
}
