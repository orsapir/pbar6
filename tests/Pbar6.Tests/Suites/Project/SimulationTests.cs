using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Laptop.Simulation;
using Pbar6.Laptop.Simulation.Probing;
using Pbar6.Laptop.Simulation.Scenarios;
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Project;

public static class SimulationTests
{
    private const int SampleSize = 120;

    private static readonly IScenario[] Scenarios = [new NormalRun(), new RunTwice(), new DyingWorker(), new LiveChanges(), new MissingRecords()];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("every simulated situation ends right for a good script, and no database changes", GoodScriptPasses),
        new("a script that only adds missing records is right too, and leaves the others as they are", AddingScriptPasses),
        new("the simulation finds a script that can't be repeated", UnrepeatableScriptIsFound),
        new("a record that fits the filter only during the run is done too, and needs no person", LateRecordsAreDone),
        new("odd values show what a script does with them", OddValuesAreShown),
    ];

    private static Task GoodScriptPasses() => ExpectEverySituationRight(TestWorld.FillCountry());

    private static Task AddingScriptPasses() => ExpectEverySituationRight(TestWorld.Define(flow => flow.Set(order => order.Risk, order => order.CustomerId > 50 ? "high" : "normal").InsertMissing()));

    private static async Task ExpectEverySituationRight(FlowDefinition<Order> definition)
    {
        await using var world = await TestWorld.Create(SampleSize * 2);
        var sample = await TakeSample(world, definition);
        foreach (var scenario in Scenarios)
        {
            var result = await scenario.Play(sample, CancellationToken.None);
            Expect.That(result.IsRight, $"'{scenario.Name}' to end right, but: {result.Details}");
        }
        await Verify.NothingChanged(world);
    }

    private static async Task UnrepeatableScriptIsFound()
    {
        await using var world = await TestWorld.Create(SampleSize);
        var counter = 0;
        var sample = await TakeSample(world, TestWorld.Define(flow => flow.Set(order => order.Note, _ => $"note {Interlocked.Increment(ref counter)}")));
        await Expect.Throws<UserDecisionNeededException>(() => new RunTwice().Play(sample, CancellationToken.None));
    }

    private static async Task LateRecordsAreDone()
    {
        await using var world = await TestWorld.Create(300);
        var sample = await new SampleTaker(new AssembledScript(world.CreateScript(TestWorld.Define(flow => flow.Where(order => order.Kind == "web").Set(order => order.Risk, order => order.Amount > 500 ? "high" : "normal")))), new ExecutionSettings { RecordsPerChunk = 20 }, TimeWindow.Everything).Take(300, CancellationToken.None);
        var result = await new LiveChanges().Play(sample, CancellationToken.None);
        Expect.That(result.IsRight && !result.Details.Contains("need a person"), $"every record to be right without a person, but: {result.Details}");
    }

    private static async Task OddValuesAreShown()
    {
        await using var world = await TestWorld.Create(SampleSize);
        var sample = await TakeSample(world, TestWorld.Define(flow => flow.Set(order => order.Risk, order => order.Amount > 500 ? "high" : "normal")));
        var findings = await new ValueProber().Probe(sample, CancellationToken.None);
        Expect.That(findings.Any(finding => finding is { Field: "AMOUNT", OddValue: "very large" } && finding.Outcome.Contains("high")), "the risk of a very large amount");
        Expect.That(findings.Any(finding => finding is { Field: "AMOUNT", OddValue: "empty" } && finding.Outcome.Contains("AMOUNT does not fit")), $"what an empty amount does, but there is {string.Join("; ", findings.Where(finding => finding.Field == "AMOUNT"))}");
    }

    private static Task<SimulationSample> TakeSample(TestWorld world, FlowDefinition<Order> definition) =>
        new SampleTaker(new AssembledScript(world.CreateScript(definition)), new ExecutionSettings { RecordsPerChunk = 20 }, TimeWindow.Everything).Take(SampleSize, CancellationToken.None);
}
