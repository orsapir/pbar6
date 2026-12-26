using Pbar6.Core.Scripts;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Files;
using Pbar6.Laptop.Simulation.Memory;
using Pbar6.Scripting.Apis;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Contracts;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Sources;

public static class ContractTests
{
    private const int OrderCount = 40;
    private const string KnownId = "70";
    private const string UnknownId = "987654321";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a table keeps the contract of a source and of a target", TableKeepsContract),
        new("an index keeps the contract of a source and of a target", () => IndexKeepsContract(otherIndices: 0)),
        new("one index for each month keeps the same contract", () => IndexKeepsContract(otherIndices: 12)),
        new("a file keeps the contract of a source", FileKeepsContract),
        new("an API keeps the contract of a reader", ApiKeepsContract),
        new("the memory of a simulation keeps the contract of a source and of a target", MemoryKeepsContract),
    ];

    private static async Task TableKeepsContract()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        await SourceContract.Check(script.Source, ListIds(world), UnknownId);
        await TargetContract.Check(script.Targets[1], KnownId, UnknownId, "NOTE");
    }

    private static async Task IndexKeepsContract(int otherIndices)
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var month in Enumerable.Range(1, otherIndices)) await world.Index.CreateIndex(world.Index.NameMonth("v4", 2025, month));
        var index = world.ConnectIndex() with { Places = new SamePlaceForAll(world.Search, world.Index.ReadAlias, world.Index.MainIndex) };
        await world.Index.Refresh();
        await SourceContract.Check(new ElasticsearchRecordSource(world.Search, index.Family, index.ReadAlias, index.Schemas, new SortField("orderId", true)), ListIds(world), UnknownId);
        await TargetContract.Check(new ElasticsearchTarget("search", index, ElasticsearchValueFormat.Default), KnownId, UnknownId, "note");
    }

    private static async Task FileKeepsContract()
    {
        using var folder = new TemporaryFolder();
        var ids = Enumerable.Range(1, OrderCount).Select(number => (number * 3).ToString()).ToList();
        folder.Write("orders.jsonl", ids.Select(id => new JsonObject { ["orderId"] = int.Parse(id), ["kind"] = "web" }.ToJsonString()).Reverse());
        await SourceContract.Check(new FileRecordSource(new FileFolder(folder.Path), "orders.jsonl", "orderId"), ids, UnknownId);
    }

    private static async Task ApiKeepsContract()
    {
        var api = new AnsweringHandler(request => request.RequestUri!.Segments[^1] == UnknownId ? null : """{ "kind": "web" }""");
        await ReaderContract.Check(new ApiRecordReader(new ApiClient("api", new HttpClient(api) { BaseAddress = new Uri("http://api/") }, 2, null), "/orders/{id}"), ["1", "2"], UnknownId);
    }

    private static async Task MemoryKeepsContract()
    {
        var ids = Enumerable.Range(1, OrderCount).Select(number => number.ToString()).ToList();
        var records = new MemoryRecords(ids.Select(id => (id, new JsonObject { ["note"] = "old", ["kind"] = "web" })));
        await SourceContract.Check(new MemorySource(records), ids, UnknownId);
        await TargetContract.Check(new MemoryTarget("memory", records, ElasticsearchValueFormat.Default), "7", UnknownId, "note");
    }

    private static ReflowScript CreateScript(TestWorld world) => world.CreateScript(TestWorld.FillCountry());

    private static IReadOnlyList<string> ListIds(TestWorld world) => world.OriginalOrders.Keys.ToList();
}
