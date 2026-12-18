using System.Net;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Laptop.ApiStandIn;
using Pbar6.Scripting;
using Pbar6.Scripting.Apis;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Flows;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Apis;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Sources;

public static class SourceAndApiTests
{
    private const int OrderCount = 150;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a script fills an index from joined tables and leaves the tables alone", FillsIndexFromJoinedTables),
        new("a script sends each document to two APIs and updates the same index", AsksTwoApis),
        new("a script can send whole documents without a record of their fields", SendsWholeDocuments),
        new("an existing DTO with its own names for columns and fields can be reused", ReusesExistingDto),
        new("documents written a moment ago are found when the index is refreshed first", RefreshFindsNewestDocuments),
        new("an API is asked only once for each document", AsksEachQuestionOnce),
        new("a document that an API refuses is put aside", RefusedDocumentIsPutAside),
        new("an API that fails now and then only slows the run down", FailingApiOnlySlowsDown),
    ];

    private static async Task FillsIndexFromJoinedTables()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var definition = Reflow.From(Connections.Database("orders-db").Table<Order>("ORDERS"))
            .Join(Connections.Database("crm").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
            .Update(Connections.Index("orders"), (order, customer) => new { CustomerName = customer.Name, customer.Country, Total = Math.Round(order.Amount * 2, 2) })
            .Definition;
        var run = await world.RunToEnd(world.CreateScript(definition, onlyIndex: true));
        Expect.Equal(RunState.Passed, run.State, "state");
        var documents = await world.ReadDocuments();
        foreach (var (id, order) in world.OriginalOrders)
        {
            Expect.Equal($"Customer {order.CustomerId}", documents[id]["customerName"]!.GetValue<string>(), $"customer name of {id}");
            Expect.Equal(MadeUpData.CountryOf(order.CustomerId), documents[id]["country"]!.GetValue<string>(), $"country of {id}");
            Expect.Equal(Math.Round(order.Amount * 2, 2), documents[id]["total"]!.GetValue<double>(), $"total of {id}");
        }
        Expect.That((await world.ReadOrders()).All(row => row.Value == world.OriginalOrders[row.Key]), "the tables to stay as they are");
    }

    private static async Task AsksTwoApis()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await world.RunToEnd(CreateApiScript(world, new ApiStandInHandler(MadeUpApis.Answer)));
        Expect.Equal(RunState.Passed, run.State, "state");
        await ExpectAnswersInDocuments(world, _ => true);
    }

    private static async Task SendsWholeDocuments()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var apis = new ApiStandInHandler((path, document) => document.ContainsKey("createdAt") && document.ContainsKey("paid") && !document.ContainsKey("riskLevel") ? MadeUpApis.Answer(path, document) : new ApiStandInAnswer(HttpStatusCode.BadRequest, new JsonObject { ["error"] = "fields are missing" }));
        var definition = Reflow.From(Connections.Index("orders"))
            .Ask(Connections.Api("risk").Post<RiskAnswer>(MadeUpApis.RiskPath), document => document)
            .Ask(Connections.Api("delivery").Post<DeliveryAnswer>(MadeUpApis.DeliveryPath), document => document)
            .Update(Connections.Index("orders"), (_, risk, delivery) => new { RiskLevel = risk.Level, risk.Score, DeliveryDays = delivery.Days })
            .Definition;
        Expect.Equal(RunState.Passed, (await world.RunToEnd(CreateApiScript(world, apis, definition))).State, "state");
        await ExpectAnswersInDocuments(world, _ => true);
        ExpectAboutOneCallForEachQuestion(apis);
    }

    private static async Task RefreshFindsNewestDocuments()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var newest = world.OriginalOrders["70"] with { OrderId = 999_999 };
        await world.Index.Put(world.Index.MainIndex, "999999", OrderDocuments.ToOldDocument(newest));
        var refreshed = new ElasticsearchRecordSource(world.Search, world.ConnectIndex().Family, world.Index.ReadAlias, world.ConnectIndex().Schemas, new SortField("orderId", true), refreshFirst: true);
        var found = await refreshed.ReadNext(KeyRange.Everything, new BatchLimit(10_000, long.MaxValue), CancellationToken.None);
        Expect.That(found.Any(record => record.Id == "999999"), "the newest document to be found");
        Expect.Equal(OrderCount + 1L, (await refreshed.PlanRanges(KeyRange.Everything, 1_000, CancellationToken.None)).RecordCount, "planned documents");
    }

    private static async Task ReusesExistingDto()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var mapping = TableMappingFactory.Create(typeof(ExistingOrderDto), "ORDERS", typeof(ExistingOrderDto).GetProperty(nameof(ExistingOrderDto.Number)));
        var rowFormat = new SqlValueFormat(world.OrderDatabase.Dialect).SerializerOptions;
        var source = new SqlRecordSource(world.OrderDatabase, mapping);
        IRecordTarget[] targets = [new ElasticsearchTarget("search", world.ConnectIndex(), ElasticsearchValueFormat.Default), new SqlRecordTarget("orders-db", world.OrderDatabase, mapping, source)];
        var definition = Reflow.Table<ExistingOrderDto>("ORDERS").Set(order => order.Danger, order => order.IsBig ? "high" : "normal").Definition;
        var script = new ReflowScript("orders-dto", "version 1", source, targets, new TypedRecordComputation<ExistingOrderDto>(definition, [], targets, rowFormat), definition.Mode, new HashSet<string>());
        Expect.Equal(RunState.Passed, (await world.RunToEnd(script)).State, "state");
        var (rows, documents) = (await world.ReadOrders(), await world.ReadDocuments());
        foreach (var (id, order) in world.OriginalOrders)
        {
            Expect.Equal(MadeUpApis.LevelFor(order.Amount), rows[id].Risk, $"column RISK of {id}");
            Expect.Equal(MadeUpApis.LevelFor(order.Amount), documents[id]["riskLevel"]!.GetValue<string>(), $"field riskLevel of {id}");
        }
    }

    private static async Task AsksEachQuestionOnce()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var apis = new ApiStandInHandler(MadeUpApis.Answer);
        await world.RunToEnd(CreateApiScript(world, apis));
        ExpectAboutOneCallForEachQuestion(apis);
    }

    private static void ExpectAboutOneCallForEachQuestion(ApiStandInHandler apis)
    {
        const int CallsForSample = 2 * 2 * 20;
        Expect.That(apis.Calls <= 2 * OrderCount + CallsForSample, $"about two calls for each document, also after the second pass, but there were {apis.Calls}");
    }

    private static async Task RefusedDocumentIsPutAside()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var apis = new ApiStandInHandler((path, document) => document["orderId"]!.GetValue<long>() == 1_400 ? new ApiStandInAnswer(HttpStatusCode.BadRequest, new JsonObject { ["error"] = "unknown address" }) : MadeUpApis.Answer(path, document));
        var report = await world.ReportOn(await world.RunToEnd(CreateApiScript(world, apis)));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.That(report.FirstItems.Single() is { RecordId: "1400" } item && item.Reason.Contains("unknown address"), "the refused document with the answer of the API");
        await ExpectAnswersInDocuments(world, id => id != "1400");
    }

    private static async Task FailingApiOnlySlowsDown()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var random = new Random(1);
        var apis = new ApiStandInHandler((path, document) => random.Next(40) == 0 ? new ApiStandInAnswer(HttpStatusCode.ServiceUnavailable, null) : MadeUpApis.Answer(path, document));
        var script = CreateApiScript(world, apis);
        var run = await world.Storage.PrepareRunWithoutFailingSample(world, script, CreateApiScript(world, new ApiStandInHandler(MadeUpApis.Answer)));
        Expect.Equal(RunState.Passed, run.State, "state");
        await ExpectAnswersInDocuments(world, _ => true);
    }

    private static async Task ExpectAnswersInDocuments(TestWorld world, Func<string, bool> isExpected)
    {
        var documents = await world.ReadDocuments();
        foreach (var (id, order) in world.OriginalOrders.Where(order => isExpected(order.Key)))
        {
            Expect.Equal(MadeUpApis.LevelFor(order.Amount), documents[id]["riskLevel"]!.GetValue<string>(), $"risk of {id}");
            Expect.Equal(MadeUpApis.ScoreFor(order.Amount), documents[id]["score"]!.GetValue<int>(), $"score of {id}");
            Expect.Equal(MadeUpApis.DaysFor(order.CustomerId), documents[id]["deliveryDays"]!.GetValue<int>(), $"delivery of {id}");
        }
    }

    private static ReflowScript CreateApiScript(TestWorld world, ApiStandInHandler apis) => CreateApiScript(world, apis, Reflow.From(Connections.Index<Order>("orders"))
        .Ask(Connections.Api("risk").Post<RiskAnswer>(MadeUpApis.RiskPath), order => order)
        .Ask(Connections.Api("delivery").Post<DeliveryAnswer>(MadeUpApis.DeliveryPath), order => order)
        .Update(Connections.Index("orders"), (_, risk, delivery) => new { RiskLevel = risk.Level, risk.Score, DeliveryDays = delivery.Days })
        .Definition);

    private static ReflowScript CreateApiScript<TDocument>(TestWorld world, ApiStandInHandler apis, FlowDefinition<TDocument> definition) where TDocument : class
    {
        var client = new ApiClient("apis", new HttpClient(apis) { BaseAddress = new Uri("http://apis/") }, 4, null);
        IRowLookup[] lookups = [new ApiLookup(client, MadeUpApis.RiskPath, typeof(RiskAnswer)), new ApiLookup(client, MadeUpApis.DeliveryPath, typeof(DeliveryAnswer))];
        var index = world.ConnectIndex();
        IRecordTarget[] targets = [new SourceIndexTarget("orders", index, ElasticsearchValueFormat.Default)];
        var source = new ElasticsearchRecordSource(world.Search, index.Family, world.Index.ReadAlias, index.Schemas, new SortField("orderId", true));
        return new ReflowScript("orders-apis", "version 1", source, targets, new TypedRecordComputation<TDocument>(definition, lookups, targets, ElasticsearchValueFormat.Default.SerializerOptions), definition.Mode, new HashSet<string>());
    }
}
