using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Flows;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Copying;

public static class TableCopyTests
{
    private const int OrderCount = 60;

    private static readonly long[] LostIds = [30, 200, 410];
    private static readonly ExecutionSettings OneAfterTheOther = TestWorld.QuickSettings with { ParallelBatches = 1 };

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("missing rows are copied from the table of another database, and undo removes them", MissingRowsAreCopied),
        new("an upsert between two tables corrects rows that differ", DifferentRowsAreCorrected),
        new("a new row without its ID is refused", RowWithoutIdIsRefused),
        new("a row that somebody else adds in the meantime is not overwritten", OthersAreNotOverwritten),
        new("a row that a service changes after the run added it is shown to a person", LaterChangesAreShown),
        new("a copy between tables names every column that the script forgot", ForgottenColumnIsNamed),
    ];

    private static async Task MissingRowsAreCopied()
    {
        await using var other = await TestWorld.Create(OrderCount);
        await using var world = await CreateWorldWithLostRows();
        await world.Tables.Save(world.OriginalOrders["10"] with { Note = "changed here" }, CancellationToken.None);
        var script = CreateCopy(world, other, Copy().InsertMissing().Definition);
        var run = await world.RunToEnd(script, keepOldValues: true);
        Expect.Equal(RunState.Passed, run.State, $"state, because of {string.Join("; ", (await world.ReportOn(run)).FirstItems.Select(item => item.Reason).Take(3))}");
        var rows = await world.ReadOrders();
        Expect.Equal(OrderCount, rows.Count, "rows");
        foreach (var id in LostIds) Expect.Equal(other.OriginalOrders[id.ToString()], rows[id.ToString()], $"row {id}");
        Expect.Equal("changed here", rows["10"].Note, "note of a row that was there");
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: true, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(script)).State, "state after undo");
        Expect.Equal(OrderCount - LostIds.Length, (await world.ReadOrders()).Count, "rows after undo");
    }

    private static async Task DifferentRowsAreCorrected()
    {
        await using var other = await TestWorld.Create(OrderCount);
        await using var world = await CreateWorldWithLostRows();
        await world.Tables.Save(world.OriginalOrders["10"] with { Amount = 1, Note = null }, CancellationToken.None);
        Expect.Equal(RunState.Passed, (await world.RunToEnd(CreateCopy(world, other, Copy().Upsert().Definition))).State, "state");
        foreach (var (id, row) in await world.ReadOrders()) Expect.Equal(other.OriginalOrders[id], row, $"row {id}");
    }

    private static async Task RowWithoutIdIsRefused()
    {
        await using var other = await TestWorld.Create(OrderCount);
        await using var world = await CreateWorldWithLostRows();
        var definition = Reflow.From(Connections.Database("other-db").Table<Order>("ORDERS")).Update(Connections.Database("orders-db").Table<Order>("ORDERS"), order => new { order.CustomerId, order.ProductId, order.Kind, order.Amount, order.CreatedAt, order.Paid, order.Note, order.Country, order.Risk }).InsertMissing().Definition;
        var report = await world.ReportOn(await world.RunToEnd(CreateCopy(world, other, definition)));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.That(report.FirstItems.All(item => item.Reason.Contains("ORDER_ID")), $"the column that is missing, but it says: {report.FirstItems[0].Reason}");
        Expect.Equal(OrderCount - LostIds.Length, (await world.ReadOrders()).Count, "rows");
    }

    private static async Task OthersAreNotOverwritten()
    {
        foreach (var isUpsert in new[] { false, true })
        {
            await using var other = await TestWorld.Create(OrderCount);
            await using var world = await CreateWorldWithLostRows();
            var added = world.OriginalOrders["30"] with { Note = "added by the service" };
            var addsOne = new ActionAtFirst(ExecutionPoint.BeforeWrite, () => world.Tables.Save(added, CancellationToken.None));
            var engine = world.CreateEngine(CreateCopy(world, other, (isUpsert ? Copy().Upsert() : Copy().InsertMissing()).Definition), OneAfterTheOther, addsOne);
            var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None));
            var expected = isUpsert ? other.OriginalOrders["30"] : added;
            Expect.Equal(expected, (await world.ReadOrders())["30"], $"every column of the row that the service added, {(isUpsert ? "with the values of the source" : "as the service wrote it")}");
            Expect.Equal(isUpsert ? RunState.Passed : RunState.NeedsDecision, report.Run.State, "state");
            if (!isUpsert) Expect.That(report.FirstItems.Single() is { RecordId: "30" } item && item.Reason.Contains("NOTE is \"added by the service\""), $"a person to be told about the row, but it says: {string.Join("; ", report.FirstItems)}");
        }
    }

    private static async Task LaterChangesAreShown()
    {
        foreach (var isUpsert in new[] { false, true })
        {
            await using var other = await TestWorld.Create(OrderCount);
            await using var world = await CreateWorldWithLostRows();
            var changed = other.OriginalOrders["30"] with { Note = "changed by the service" };
            var script = CreateCopy(world, other, (isUpsert ? Copy().Upsert() : Copy().InsertMissing()).Definition);
            var engine = world.CreateEngine(script, observer: new ActionBeforeSecondPass(world, () => world.Tables.Save(changed, CancellationToken.None), script.Name));
            var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None));
            Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
            Expect.That(report.FirstItems.Single() is { RecordId: "30" } item && item.Reason.Contains("NOTE is \"changed by the service\""), $"a person to be told about the row, but it says: {string.Join("; ", report.FirstItems)}");
            Expect.Equal(changed, (await world.ReadOrders())["30"], "every column of the row that the service changed");
        }
    }

    private static async Task ForgottenColumnIsNamed()
    {
        await using var world = await TestWorld.Create(5);
        var inspector = new TableFieldInspector(world.OrderDatabase, "ORDERS");
        var fields = TableMappingFactory.Create(typeof(Order), "ORDERS", null).Columns.Select(column => new UsedField(column.Name, column.Type, true)).ToList();
        Expect.Equal(0, (await inspector.InspectFields(FieldUsage.Copies, fields, CancellationToken.None)).Count(concern => concern.Concern == Concern.CertainlyWrong), "problems when every column is named");
        var concerns = await inspector.InspectFields(FieldUsage.Copies, fields.Where(field => field.Name is not "NOTE").ToList(), CancellationToken.None);
        Expect.Equal("NOTE", string.Join(' ', concerns.Where(concern => concern.Concern == Concern.CertainlyWrong).Select(concern => concern.Field)), "column that would be lost");
        Expect.Equal(0, (await inspector.InspectFields(FieldUsage.Reads, fields.Take(2).ToList(), CancellationToken.None)).Count, "problems when a script only reads");
    }

    private static Flow<Order> Copy() => Reflow.From(Connections.Database("other-db").Table<Order>("ORDERS")).Update(Connections.Database("orders-db").Table<Order>("ORDERS"), order => order);

    private static async Task<TestWorld> CreateWorldWithLostRows()
    {
        var world = await TestWorld.Create(OrderCount);
        foreach (var id in LostIds) await world.Tables.Delete(id, CancellationToken.None);
        return world;
    }

    private static ReflowScript CreateCopy(TestWorld world, TestWorld other, FlowDefinition<Order> definition)
    {
        var mapping = TableMappingFactory.Create(typeof(Order), "ORDERS", null);
        var source = new SqlRecordSource(other.OrderDatabase, mapping);
        IRecordTarget[] targets = [new OtherTableTarget("orders-db/ORDERS", new SqlRecordTarget("orders-db", world.OrderDatabase, mapping, new SqlRecordSource(world.OrderDatabase, mapping)))];
        return new ReflowScript("copy", "version 1", source, targets, new TypedRecordComputation<Order>(definition, [], targets, new SqlValueFormat(other.OrderDatabase.Dialect).SerializerOptions), definition.Mode, new HashSet<string>());
    }
}
