using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.Suites.Checks;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Clocks;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Schemas;

public static class MoveTests
{
    private const int OrderCount = 120;
    private const string NewNote = "new note";

    private static readonly DateTime OldMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 15, 0, 0, 0, DateTimeKind.Utc).AddMonths(-3);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a name of the last days or months may only move to a name for older documents of the same time", OnlyOldNamesMove),
        .. from isReadable in new[] { false, true }
           from isSource in new[] { false, true }
           select new TestCase($"a run waits for the job that moves old documents to {(isReadable ? "an index that is readable already" : "a new index")}, and brings back its values{(isSource ? ", when it reads the index too" : "")}", () => RunOutlivesMove(isReadable, isSource)),
        new("three pods bring back the values of a run also when the job keeps the old index", () => RunOutlivesMove(isReadable: false, isSource: false, keepsOldIndex: true, pods: 3)),
        new("three pods that read the index too bring back their values also when the job keeps the old index", () => RunOutlivesMove(isReadable: false, isSource: true, keepsOldIndex: true, pods: 3)),
        new("a job that ends between two questions of a run is noticed", EndOfJobIsNoticed),
        new("a run that wants few documents puts no other one aside while a job moves them", OthersAreLeftAlone),
        new("an index with other documents does not hold a run up", StrangerDoesNotHoldUp),
        new("fields says when an index fits to no name in the settings", StrangeNamesAreSaid),
        new("a comparison names a document that is in two indices", () => ComparisonFindsTwins(otherIndices: 0)),
        new("a comparison names a document that is in two of many indices", () => ComparisonFindsTwins(otherIndices: 12)),
    ];

    private static Task OnlyOldNamesMove()
    {
        var naming = new IndexNaming([new IndexNameRule(new IndexNamePattern("x-{yyyy}.{mm}.{dd}-y"), LastDays: 90), new IndexNameRule(new IndexNamePattern("x-old-{yyyy}-{mm}"))]);
        var now = new DateTime(2026, 12, 26, 14, 0, 0, DateTimeKind.Utc);
        Expect.That(naming.MayMove("x-2026.09.26-y", "x-old-2026-09", now), "an index older than the limit to move");
        Expect.That(naming.MayMove("x-2026.10.05-y", "x-old-2026-10", now), "an index near the limit to move, because the job may count in another way");
        Expect.That(!naming.MayMove("x-2026.09.26-y", "x-old-2026-08", now), "no move into another month");
        Expect.That(!naming.MayMove("x-2026.12.20-y", "x-old-2026-12", now), "a new index to stay");
        Expect.That(!naming.MayMove("x-old-2026-09", "x-2026.09.26-y", now) && !naming.MayMove("x-2026.09.26-y", "x-2026.09.27-y", now), "no move back, and none to another day");
        var homes = new DocumentHomeFinder(naming, "createdAt", new CalculatedNameParts([]), new FixedClock(now));
        Expect.Equal(("x-2026.09.28-y", "x-old-2026-09"), (FindHome("2026-09-28T00:00:00Z"), FindHome("2026-09-27T23:59:59Z")), "homes at the limit of 90 days");
        return Task.CompletedTask;

        string? FindHome(string time) => homes.Find(new JsonObject { ["createdAt"] = time }).Home?.NameFor(null);
    }

    private static async Task RunOutlivesMove(bool isReadable, bool isSource, bool keepsOldIndex = false, int pods = 1)
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (old, moved, copies) = await PrepareMove(world, isReadable);
        foreach (var (id, document) in copies.Take(OrderCount / 2)) await world.Index.Put(moved, id, document);
        var settings = TestWorld.QuickSettings with { OpenPercentBeforeStop = 100, OpenRecordsBeforeStop = OrderCount };
        var opened = await world.CreateEngine(CreateScript(world, isSource), settings).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var working = Task.WhenAll(Enumerable.Range(1, pods).Select(_ => Task.Run(() => world.CreateEngine(CreateScript(world, isSource), settings).WorkOn(opened, CancellationToken.None))));
        await WaitUntilOnlyTheJobIsMissing(world, opened.ScriptName);
        foreach (var (id, document) in copies) await world.Index.Put(moved, id, document);
        Expect.That(!working.IsCompleted, "the run to wait for the job");
        if (!isReadable) await world.Index.SwitchAlias(old, moved);
        if (!keepsOldIndex) await world.Index.DeleteIndex(old);
        var run = (await working)[0];
        Expect.Equal(RunState.Passed, run.State, $"state after the job. {run.Reason} {(await world.ReportOn(run)).FirstItems.FirstOrDefault()?.Reason}");
        var lost = (await world.Index.ReadAll(moved)).Values.Count(document => document["note"]?.ToString() != NewNote);
        Expect.Equal(0, lost, "documents that lost their new value");
    }

    private static async Task EndOfJobIsNoticed()
    {
        const string Old = "x-2026.09.01-y", Moved = "x-old-2026-09", Alias = "read-x";
        var hasEnded = false;
        using var server = new HttpClient(new AnsweringHandler(request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/_alias", StringComparison.Ordinal))
            {
                hasEnded = true;
                return """{ "hits": { "hits": [] } }""";
            }
            return hasEnded ? $$$"""{ "{{{Moved}}}": { "aliases": { "{{{Alias}}}": {} } } }""" : $$$"""{ "{{{Old}}}": { "aliases": { "{{{Alias}}}": {} } }, "{{{Moved}}}": { "aliases": {} } }""";
        })) { BaseAddress = new Uri("http://search/") };
        var client = new ElasticsearchClient(server);
        var naming = new IndexNaming([new IndexNameRule(new IndexNamePattern("x-{yyyy}.{mm}.{dd}-y"), LastDays: 90), new IndexNameRule(new IndexNamePattern("x-old-{yyyy}-{mm}"))]);
        var index = new ElasticsearchIndex(client, Alias, new IndexFamilyReader(client, Alias, naming), new IndexSchemas(naming, new Dictionary<string, IReadOnlyDictionary<string, string>>()), new NoFollower(), new SamePlaceForAll(client, Alias, null));
        Expect.Equal(new StructureState(Moved, null), await new ElasticsearchTarget("search", index, ElasticsearchValueFormat.Default).ReadStructure(CancellationToken.None), "the new index, because the old one was gone when the run asked for its documents");
    }

    private static async Task OthersAreLeftAlone()
    {
        foreach (var isSource in new[] { false, true })
        {
            await using var world = await TestWorld.Create(OrderCount);
            var (_, moved, copies) = await PrepareMove(world, isReadable: true);
            foreach (var (id, document) in copies) await world.Index.Put(moved, id, document);
            await world.Index.Count(moved);
            var wanted = TestWorld.Define(flow => flow.Where(order => order.OrderId == 70).Set(order => order.Note, order => NewNote));
            var engine = world.CreateEngine(CreateScript(world, isSource, wanted));
            var run = await engine.OpenOrJoin(new RunRequest(), CancellationToken.None);
            using var stop = new CancellationTokenSource();
            var working = engine.WorkOn(run, stop.Token);
            await WaitUntilOnlyTheJobIsMissing(world, run.ScriptName);
            Expect.Equal("70", string.Join(", ", (await world.ReportOn(run)).FirstItems.Select(item => item.RecordId)), "records that wait for the job");
            await stop.CancelAsync();
            try { await working; }
            catch (OperationCanceledException) { }
        }
    }

    private static async Task StrangerDoesNotHoldUp()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (_, moved, copies) = await PrepareMove(world, isReadable: false);
        foreach (var (id, document) in copies.Take(OrderCount / 2)) await world.Index.Put(moved, $"other-{id}", document);
        Expect.Equal(RunState.Passed, (await world.RunToEnd(CreateScript(world, isSource: false))).State, "state");
    }

    private static async Task StrangeNamesAreSaid()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await PrepareMove(world, isReadable: true);
        var target = new ElasticsearchTarget("search", Connect(world), ElasticsearchValueFormat.Default);
        Expect.Equal(0, (await target.InspectFields(FieldUsage.Writes, [], CancellationToken.None)).Count, "concerns when every index fits to a name");
        await world.Index.CreateIndex(world.Index.OlderIndex);
        var concern = (await target.InspectFields(FieldUsage.Writes, [], CancellationToken.None)).Single();
        Expect.That(concern.Concern == Concern.WorthALook && concern.Explanation.Contains($"1 of 3 indices fit to no entry of 'names' in the settings, such as {world.Index.OlderIndex}"), $"the index without a name, but it says: {concern.Explanation}");
    }

    private static async Task ComparisonFindsTwins(int otherIndices)
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var month in Enumerable.Range(1, otherIndices)) await world.Index.CreateIndex(world.Index.NameMonth("v4", 2025, month));
        await world.Index.CreateIndex(world.Index.OlderIndex);
        await world.Index.Put(world.Index.OlderIndex, "70", OrderDocuments.ToOldDocument(world.OriginalOrders["70"]));
        await world.Index.Count(world.Index.OlderIndex);
        var group = (await HermeticTests.Inspect(world, saves: false)).OpenGroups.Single();
        Expect.That(group is { ExampleId: "70", Records: 1 } && group.Pattern.Contains("two indices"), $"the document that is there twice, but it says: {group.Pattern} for {group.ExampleId}");
    }

    private static async Task<(string Old, string Moved, IReadOnlyDictionary<string, JsonObject> Copies)> PrepareMove(TestWorld world, bool isReadable)
    {
        var (old, moved) = (world.Index.NameMonth("v4", OldMonth.Year, OldMonth.Month), world.Index.NameMonth("old", OldMonth.Year, OldMonth.Month));
        foreach (var order in world.OriginalOrders.Values) await world.Tables.Save(order with { CreatedAt = OldMonth }, CancellationToken.None);
        await world.Index.CreateIndex(old);
        await world.Index.Fill(old, world.OriginalOrders.Values.Select(order => order with { CreatedAt = OldMonth }));
        await world.Index.DeleteIndex(world.Index.MainIndex);
        if (isReadable) await world.Index.CreateIndex(moved);
        else await world.Index.CreateIndexWithoutAlias(moved);
        return (old, moved, await world.Index.ReadAll(old));
    }

    private static async Task WaitUntilOnlyTheJobIsMissing(TestWorld world, string script)
    {
        for (var quiet = 0; quiet < 10; await Task.Delay(20))
            quiet = await world.Storage.Runs.FindNewest(script, CancellationToken.None) is { Phase: RunPhase.SecondPass } run && (await world.ReportOn(run)).WaitingChunks == 0 ? quiet + 1 : 0;
    }

    private static ReflowScript CreateScript(TestWorld world, bool isSource, FlowDefinition<Order>? wanted = null)
    {
        var definition = wanted ?? TestWorld.Define(flow => flow.Set(order => order.Note, order => NewNote));
        var script = world.CreateScript(definition, onlyIndex: true, index: Connect(world));
        if (!isSource) return script;
        IRecordTarget itself = new SourceIndexTarget("search", Connect(world), ElasticsearchValueFormat.Default);
        return script with
        {
            Source = new IndexRecordSource(Connect(world), new SortField("orderId", true)),
            Targets = [itself],
            Computation = new TypedRecordComputation<Order>(definition, [], [itself], ElasticsearchValueFormat.Default.SerializerOptions),
        };
    }

    private static ElasticsearchIndex Connect(TestWorld world)
    {
        var pattern = world.Index.NameMonth("v4", 0, 0).Replace("-0-00", "-{yyyy}-{mm}");
        var naming = new IndexNaming([new IndexNameRule(new IndexNamePattern(pattern), 3), new IndexNameRule(new IndexNamePattern(pattern.Replace("-v4-", "-old-")))]);
        var family = new IndexFamilyReader(world.Search, world.Index.ReadAlias, naming);
        var schemas = new IndexSchemas(naming, new Dictionary<string, IReadOnlyDictionary<string, string>>());
        var places = new PlaceByDocument(naming, new DocumentHomeFinder(naming, "createdAt", new CalculatedNameParts([]), TimeProvider.System), world.Index.ReadAlias);
        return new ElasticsearchIndex(world.Search, world.Index.ReadAlias, family, schemas, new NextIndexFollower(new CurrentDocumentCopier(world.Search, family, schemas), schemas), places);
    }
}
