using Pbar6.Core.Problems;
using Pbar6.Core.Values;
using Pbar6.Elasticsearch.Reindexing.Comparing;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;
using Pbar6.Tests.World.Helpers;
using Pbar6.Tool.Commands.Data;

namespace Pbar6.Tests.Suites.Sources;

public static class CompareTests
{
    private const int OrderCount = 60;
    private const int OrdersOfTwoParts = 1_500;
    private const string MissingOrder = "70";
    private const string ChangedOrder = "80";
    private const string ExtraOrder = "999999";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("comparing two indices shows every kind of difference and changes nothing", ComparingChangesNothing),
        new("two indices are repaired only before the switch, in the right order, and for the right month", WrongRepairsAreRefused),
        new("a repair of an index deletes nothing by itself, and says what is left", RepairDeletesOnlyWhenAsked),
        new("a repair stops when the switch happens in the middle", RepairStopsAtSwitch),
        new("the comparison of an index that does not exist says so", UnknownIndexIsExplained),
    ];

    private static async Task ComparingChangesNothing()
    {
        await using var world = await CreateDifferentIndices();
        var before = await world.Index.ReadAll(world.Index.NextIndex);
        var result = await IndexComparisons.Create(world).Compare(world.Index.MainIndex, world.Index.NextIndex, CancellationToken.None);
        Expect.That(result.Differences.ToHashSet().SetEquals(
            [new(MissingOrder, DifferenceKind.MissingInNew), new(ChangedOrder, DifferenceKind.OtherValues), new(ExtraOrder, DifferenceKind.OnlyInNew)]), $"three differences, but there are {string.Join("; ", result.Differences)}");
        Expect.Equal((long)OrderCount, result.Documents, "documents");

        var output = new RecordedOutput();
        new ComparisonPrinter(output).Print(result, world.Index.MainIndex, world.Index.NextIndex);
        Expect.That(output.Lines.Any(line => line.Contains(ExtraOrder) && line.Contains("A repair leaves them there")), $"a warning about {ExtraOrder}, but it says: {string.Join("; ", output.Lines)}");

        var after = await world.Index.ReadAll(world.Index.NextIndex);
        Expect.That(before.Count == after.Count && before.All(document => JsonValues.AreSame(document.Value, after[document.Key])), "the new index to be as before");
    }

    private static async Task WrongRepairsAreRefused()
    {
        await using var world = await CreateDifferentIndices();
        var (current, next) = (world.Index.MainIndex, world.Index.NextIndex);
        var guard = IndexComparisons.CreateGuard(world);
        Expect.Equal(null, await guard.FindObjection(current, next, CancellationToken.None), "objection before the switch");
        await ExpectRefusal(world, next, current, "wrong order");
        await ExpectRefusal(world, current, world.Index.NameMonth(NewSchema.Version, 2001, 1), $"The next version of {current} is {next}");

        await world.Index.SwitchAlias(current, next);
        await ExpectRefusal(world, current, next, "the switch has happened");
    }

    private static async Task RepairDeletesOnlyWhenAsked()
    {
        await using var world = await CreateDifferentIndices();
        var (current, next) = (world.Index.MainIndex, world.Index.NextIndex);
        var careful = await IndexComparisons.CreateRepair(world).Repair(current, next, mayDelete: false, CancellationToken.None);
        Expect.Equal((2L, ExtraOrder, true, false), (careful.Repaired, careful.OnlyInNew.Single(), careful.IsDone, careful.AreEqual), "result without a permission to delete");
        Expect.Equal(OrderCount + 1, (await world.Index.ReadAll(next)).Count, "documents, with the one that only the new index has");
        var output = new RecordedOutput();
        new ComparisonPrinter(output).Print(careful, next, "pbar compare A B --index orders --repair");
        Expect.That(output.Lines.Single() is var line && line.Contains(ExtraOrder) && line.Contains("--repair --may-delete"), $"what to type when it should go, but it says: {output.Lines.Single()}");
        var allowed = await IndexComparisons.CreateRepair(world).Repair(current, next, mayDelete: true, CancellationToken.None);
        Expect.Equal((1L, true), (allowed.Repaired, allowed.AreEqual), "result with the permission");
        Expect.Equal(OrderCount, (await world.Index.ReadAll(next)).Count, "documents after that");
    }

    private static async Task RepairStopsAtSwitch()
    {
        var moment = new ActsDuringFirstWrite();
        await using var world = await TestWorld.Create(OrdersOfTwoParts, faults: moment);
        await world.Index.CreateIndexWithoutAlias(world.Index.NextIndex);
        moment.Act = () => world.Index.SwitchAlias(world.Index.MainIndex, world.Index.NextIndex);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => IndexComparisons.CreateRepair(world).Repair(world.Index.MainIndex, world.Index.NextIndex, mayDelete: false, CancellationToken.None));
        Expect.That(problem.Message.Contains("the switch has happened"), $"the reason, but it says: {problem.Message}");
        var copied = (await world.Index.ReadAll(world.Index.NextIndex)).Count;
        Expect.That(copied is > 0 and < OrdersOfTwoParts, $"only the part before the switch, but {copied} documents were copied");
    }

    private static async Task UnknownIndexIsExplained()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => IndexComparisons.Create(world).Compare(world.Index.MainIndex, world.Index.NextIndex, CancellationToken.None));
        Expect.That(problem.Message.Contains($"{world.Index.NextIndex} can't be read"), $"the name of the index, but it says: {problem.Message}");
    }

    private static async Task ExpectRefusal(TestWorld world, string oldIndex, string newIndex, string reason)
    {
        var before = await world.Index.ReadAll(world.Index.NextIndex);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => IndexComparisons.CreateRepair(world).Repair(oldIndex, newIndex, mayDelete: true, CancellationToken.None));
        Expect.That(problem.Message.Contains(reason), $"'{reason}', but it says: {problem.Message}");
        Expect.Equal(before.Count, (await world.Index.ReadAll(world.Index.NextIndex)).Count, "documents after the refusal");
    }

    private static async Task<TestWorld> CreateDifferentIndices()
    {
        var world = await TestWorld.Create(OrderCount);
        var (current, next) = (world.Index.MainIndex, world.Index.NextIndex);
        await world.Index.CreateIndexWithoutAlias(next);
        await world.Index.CopyAll(current, next);
        await world.Index.RemoveFrom(next, MissingOrder);
        var changed = OrderDocuments.ToOldDocument(world.OriginalOrders[ChangedOrder] with { Note = "changed" });
        await world.Index.Put(next, ChangedOrder, NewSchema.Convert(changed));
        await world.Index.Put(next, ExtraOrder, NewSchema.Convert(OrderDocuments.ToOldDocument(world.OriginalOrders[MissingOrder] with { OrderId = 999_999 })));
        return world;
    }
}
