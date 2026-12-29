using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Reindexing.Comparing;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;
using Pbar6.Tests.World.Faults;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Sources;

public static class ReindexTests
{
    private const int OrderCount = 150;
    private const int LatestStart = 90;

    private static readonly int JobRuns = TestWorld.UsesRealDatabases ? 4 : 25;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("an index name pattern accepts only names that fit", PatternAcceptsFittingNames),
        new("only a newer version of the same period replaces an index", NewerVersionOfSamePeriodReplaces),
        new("a run writes to both indices during a reindex", WritesToBothIndices),
        new("documents of other months are not copied into the new index", OtherMonthsStayOut),
        new("the comparison repairs what a blind reindex job overwrote", ComparisonRepairsBlindJob),
        new($"the reindex job switches and deletes the index during {JobRuns} runs, and every document is right", () => JobDuringRunLosesNothing(keepsOldIndex: false)),
        new($"the reindex job switches and keeps the old index during {JobRuns} runs, and every document is right", () => JobDuringRunLosesNothing(keepsOldIndex: true)),
        new("an index that was deleted a moment ago is never read as empty", DeletedIndexIsNotEmpty),
        new("an old index that came back empty hides no document", ReturnedIndexHidesNothing),
        new("a run never deletes a document of the next index", FollowerDeletesNothing),
        new("an old index that came back empty deletes nothing from the new one", ReturnedIndexDeletesNothing),
        new("a write after the switch goes to nobody and does not bring the old index back", LateWriteIsRepeated),
        new("a write that meets the switch is done again in the new index", WriteDuringSwitchIsRepeated),
        new("a script works on an index whose new schema renamed fields, also when undone", RenamedFieldsAreFound),
        new("a run warns when a reindex is still running", RunningReindexIsReported),
        new("a run still starts when the index is replaced while it opens", SwitchDuringOpeningIsHarmless),
    ];

    private static Task PatternAcceptsFittingNames()
    {
        var pattern = new IndexNamePattern("orders-{version}-{yyyy}-q{quarter}");
        Expect.Equal("orders-*-*-q*", pattern.Wildcard, "wildcard");
        Expect.That(pattern.Matches("orders-v4-2026-q4"), "orders-v4-2026-q4 to fit");
        Expect.That(!pattern.Matches("orders-temp-fix") && !pattern.Matches("orders-v4-2026-q5"), "other names not to fit");
        return Task.CompletedTask;
    }

    private static Task NewerVersionOfSamePeriodReplaces()
    {
        var pattern = new IndexNaming([new IndexNameRule(new IndexNamePattern("orders-{version}-{yyyy}-{mm}"))]);
        Expect.That(pattern.IsNewerVersion("orders-v10-2026-12", "orders-v9-2026-12"), "v10 to be newer than v9");
        Expect.That(!pattern.IsNewerVersion("orders-v3-2026-12", "orders-v4-2026-12"), "a leftover of an older version not to replace anything");
        Expect.That(!pattern.IsNewerVersion("orders-v5-2026-12", "orders-v4-2026-11"), "another month not to be replaced");
        return Task.CompletedTask;
    }

    private static async Task WritesToBothIndices()
    {
        await using var world = await CreateWorldWithNextIndex();
        Expect.Equal(RunState.Passed, (await RunAndEndReindex(world, () => ExpectEqualIndices(world))).State, "state");
    }

    private static async Task OtherMonthsStayOut()
    {
        await using var world = await CreateWorldWithNextIndex();
        await world.Index.CreateIndex(world.Index.OlderIndex);
        var inOlderIndex = world.OriginalOrders.Values.Where(order => order.OrderId % 30 == 0).ToList();
        await world.Index.Fill(world.Index.OlderIndex, inOlderIndex);
        foreach (var order in inOlderIndex) await world.Index.Remove(order.OrderId.ToString());
        Expect.Equal(RunState.Passed, (await RunAndEndReindex(world, () => Task.CompletedTask)).State, "state");
        var next = await world.Index.ReadAll(world.Index.NextIndex);
        Expect.Equal(OrderCount - inOlderIndex.Count, next.Count, "documents in the next index");
        Expect.That(inOlderIndex.All(order => !next.ContainsKey(order.OrderId.ToString())), "no document of the older index in the next one");
    }

    private static async Task ComparisonRepairsBlindJob()
    {
        await using var world = await CreateWorldWithNextIndex();
        var oldCopies = await world.ReadDocuments();
        await RunAndEndReindex(world, async () =>
        {
            foreach (var (id, document) in oldCopies) await world.Index.Put(world.Index.NextIndex, id, NewSchema.Convert(document));
            await world.Index.Put(world.Index.NextIndex, "999999", NewSchema.Convert(OrderDocuments.ToOldDocument(world.OriginalOrders["70"] with { OrderId = 999_999 })));
            var result = await Repair(world);
            Expect.Equal(((long)OrderCount, OrderCount + 1L, true), (result.Documents, result.Repaired, result.AreEqual), "documents, repaired and equal");
            await ExpectEqualIndices(world);
        });
    }

    private static async Task<RunInfo> RunAndEndReindex(TestWorld world, Func<Task> whileReindexIsOpen)
    {
        var running = world.RunToEnd(CreateScript(world));
        while (!running.IsCompleted && !await RunWaitsForReindex(world)) await Task.Delay(20);
        Expect.That(!running.IsCompleted, "the run to wait while the reindex is open");
        await whileReindexIsOpen();
        await world.Index.SwitchAlias(world.Index.MainIndex, world.Index.NextIndex);
        await world.Index.DeleteIndex(world.Index.MainIndex);
        return await running;
    }

    private static async Task<bool> RunWaitsForReindex(TestWorld world)
    {
        if (await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None) is not { Phase: RunPhase.SecondPass } run) return false;
        var report = await world.ReportOn(run);
        return report.WaitingChunks == 0 && report.CountsOf(RunPhase.SecondPass).Read > 0;
    }

    private static async Task JobDuringRunLosesNothing(bool keepsOldIndex)
    {
        for (var seed = 1; seed <= JobRuns; seed++)
        {
            try { await RunJobDuringRun(seed, keepsOldIndex); }
            catch (TestFailedException problem) { throw new TestFailedException($"seed {seed}: {problem.Message}"); }
        }
    }

    private static async Task RunJobDuringRun(int seed, bool keepsOldIndex)
    {
        await using var world = await TestWorld.Create(OrderCount, seed);
        var observer = new RunsJobDuringRun(world.Index, () => seed % 2 == 0 ? Repair(world) : Task.CompletedTask, new Random(seed).Next(1, LatestStart), keepsOldIndex);
        var engine = world.CreateEngine(CreateScript(world), observer: observer);
        var run = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
        await observer.Job;

        var report = await world.ReportOn(run);
        Expect.That(run.State == RunState.Passed, $"the run to pass, but it is {run.State}: {run.Reason} {string.Join("; ", report.FirstItems)}");
        Expect.Equal(0L, report.CountsOf(RunPhase.Work).Missing, "documents that were counted as missing");
        var documents = await world.Index.ReadAll(world.Index.NextIndex);
        Expect.Equal(OrderCount, documents.Count, "documents in the new index");
        foreach (var (id, order) in world.OriginalOrders)
            Expect.That(JsonValues.AreSame(NewSchema.Convert(OrderDocuments.ToDocument(Verify.WithCountry(order))).Without("risk"), documents[id].Without("risk")), $"document {id} to be complete, but it is {documents[id].ToJsonString()}");
    }

    private static async Task DeletedIndexIsNotEmpty()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var target = CreateScript(world).Targets[0];
        await target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None);
        await SwitchToNewIndex(world);
        await Expect.Throws<TransientProblemException>(() => target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None));
        await Task.Delay(TimeSpan.FromSeconds(1.1));
        Expect.Equal(1, (await target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None)).Count, "documents found under the new name");
    }

    private static async Task ReturnedIndexHidesNothing()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var target = CreateScript(world).Targets[0];
        await target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None);
        await SwitchAndBringOldIndexBack(world);
        Expect.Equal(1, (await target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None)).Count, "documents found");
    }

    private static async Task ReturnedIndexDeletesNothing()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var index = world.ConnectIndex(writesToNextIndex: true);
        var familyBeforeSwitch = new IndexFamily([world.Index.MainIndex], new Dictionary<string, string> { [world.Index.MainIndex] = world.Index.NextIndex }, [], []);
        await SwitchAndBringOldIndexBack(world);
        await Expect.Throws<TransientProblemException>(() => index.Follower.AfterWrite(world.Index.MainIndex, ["70"], familyBeforeSwitch, CancellationToken.None));
        Expect.Equal(OrderCount, (await world.Index.ReadAll(world.Index.NextIndex)).Count, "documents in the new index");
    }

    private static async Task SwitchAndBringOldIndexBack(TestWorld world)
    {
        await SwitchToNewIndex(world);
        await world.Index.CreateIndexWithoutAlias(world.Index.MainIndex);
    }

    private static async Task LateWriteIsRepeated()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var target = CreateScript(world).Targets[0];
        var change = await PlanCountry(target);
        await SwitchToNewIndex(world);
        Expect.Equal(WriteOutcome.ChangedBySomeoneElse, (await target.WriteUnchanged([change], CancellationToken.None)).Single().Outcome, "outcome");
        var names = await world.Search.Get(new IndexNamePattern(world.Index.NamePattern).Wildcard + "/_alias", CancellationToken.None);
        Expect.That(!names.ContainsKey(world.Index.MainIndex), "the deleted index to stay deleted");
    }

    private static async Task WriteDuringSwitchIsRepeated()
    {
        var moment = new ActsDuringFirstWrite();
        await using var world = await TestWorld.Create(OrderCount, faults: moment);
        var target = CreateScript(world).Targets[0];
        var change = await PlanCountry(target);
        await world.Index.CreateIndexWithoutAlias(world.Index.NextIndex);
        await world.Index.CopyAll(world.Index.MainIndex, world.Index.NextIndex);
        moment.Act = () => world.Index.SwitchAlias(world.Index.MainIndex, world.Index.NextIndex);
        Expect.Equal(WriteOutcome.ChangedBySomeoneElse, (await target.WriteUnchanged([change], CancellationToken.None)).Single().Outcome, "outcome");
    }

    private static async Task<RecordChange> PlanCountry(IRecordTarget target)
    {
        var seen = (await target.ReadByIds(["70"], FieldSelection.WholeRecord, CancellationToken.None))["70"];
        return RecordChange.Update(seen, new JsonObject { ["country"] = "IL" }, []);
    }

    private static Task SwitchToNewIndex(TestWorld world) => new ReindexJob(world.Index).Run(world.Index.MainIndex, world.Index.NextIndex, () => Task.CompletedTask);

    private static async Task SwitchDuringOpeningIsHarmless()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        Expect.Equal(RunState.Passed, (await world.RunToEnd(script with { Targets = [new FailsFirstRead(script.Targets[0]), script.Targets[1]] })).State, "state");
    }

    private static async Task RenamedFieldsAreFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await new ReindexJob(world.Index).Run(world.Index.MainIndex, world.Index.NextIndex, () => Task.CompletedTask);
        var before = await world.Index.ReadAll(world.Index.NextIndex);
        var run = await world.RunToEnd(CreateScript(world), keepOldValues: true);
        Expect.Equal(RunState.Passed, run.State, "state");
        foreach (var (id, document) in await world.Index.ReadAll(world.Index.NextIndex))
        {
            Expect.Equal(MadeUpData.CountryOf(world.OriginalOrders[id].CustomerId), document["geo"]?["country"]?.GetValue<string>(), $"geo.country of {id}");
            Expect.That(!document.ContainsKey("country"), $"document {id} not to have the old field");
        }
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(CreateScript(world))).State, "state after undo");
        foreach (var (id, document) in await world.Index.ReadAll(world.Index.NextIndex)) Expect.That(JsonValues.AreSame(before[id], document), $"document {id} to be as before");
    }

    private static async Task FollowerDeletesNothing()
    {
        await using var world = await CreateWorldWithNextIndex();
        await world.Index.CopyAll(world.Index.MainIndex, world.Index.NextIndex);
        await world.Index.Remove("70");
        var index = world.ConnectIndex(writesToNextIndex: true);
        await index.Follower.AfterWrite(world.Index.MainIndex, ["70", "80"], await index.Family.ReadNow(CancellationToken.None), CancellationToken.None);
        Expect.That((await world.Index.ReadAll(world.Index.NextIndex)).ContainsKey("70"), "the copy of a deleted document to stay in the next index");
    }

    private static async Task RunningReindexIsReported()
    {
        await using var world = await CreateWorldWithNextIndex();
        var target = (IWarningSource)CreateScript(world).Targets[0];
        var warning = (await target.FindWarnings(CancellationToken.None)).Single();
        Expect.That(warning.Contains($"pbar compare {world.Index.MainIndex} {world.Index.NextIndex}"), $"the command to run, but it says: {warning}");
        await world.Index.SwitchAlias(world.Index.MainIndex, world.Index.NextIndex);
        await world.Index.DeleteIndex(world.Index.MainIndex);
        Expect.Equal(0, (await target.FindWarnings(CancellationToken.None)).Count, "warnings after the switch");
        await world.Index.CreateIndexWithoutAlias(world.Index.MainIndex);
        Expect.That((await target.FindWarnings(CancellationToken.None)).Single().Contains("is empty"), "a warning about the index that came back");
    }

    private static Task<RepairResult> Repair(TestWorld world) => IndexComparisons.CreateRepair(world).Repair(world.Index.MainIndex, world.Index.NextIndex, mayDelete: true, CancellationToken.None);

    private static async Task<TestWorld> CreateWorldWithNextIndex()
    {
        var world = await TestWorld.Create(OrderCount);
        await world.Index.CreateIndexWithoutAlias(world.Index.NextIndex);
        return world;
    }

    private static ReflowScript CreateScript(TestWorld world) => world.CreateScript(TestWorld.FillCountry(), writesToNextIndex: true);

    private static async Task ExpectEqualIndices(TestWorld world)
    {
        var current = await world.ReadDocuments();
        var next = await world.Index.ReadAll(world.Index.NextIndex);
        Expect.Equal(current.Count, next.Count, "number of documents in the next index");
        foreach (var (id, document) in current) Expect.That(JsonValues.AreSame(NewSchema.Convert(document), next[id]), $"document {id} to be the same in both indices");
    }
}
