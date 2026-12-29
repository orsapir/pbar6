using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Commands.Running.Watching;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Undoing;

public static class UndoPermissionTests
{
    private const string AddedId = "30";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("an undo that has to delete added records waits for the word --may-delete", AddedRecordsNeedPermission),
    ];

    private static async Task AddedRecordsNeedPermission()
    {
        await using var world = await TestWorld.Create(40);
        await world.Index.Remove(AddedId);
        var definition = TestWorld.FillCountry();
        definition.Mode = WriteMode.Upsert;
        var script = world.CreateScript(definition);
        var run = await world.RunToEnd(script, keepOldValues: true);

        var problem = await Expect.Throws<UserDecisionNeededException>(() => Undo(world, script));
        Expect.That(problem.Message.Contains("--may-delete") && problem.Message.Contains("nothing was undone"), $"what to do, but it says: {problem.Message}");
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state after the refusal");
        Expect.That((await world.ReadDocuments()).ContainsKey(AddedId), "the added document to stay");

        Expect.Equal(ExitCode.Success, await Undo(world, script, "--may-delete"), "exit code after the yes");
        Expect.That(!(await world.ReadDocuments()).ContainsKey(AddedId), "the added document to be gone");
    }

    private static Task<int> Undo(TestWorld world, ReflowScript script, params string[] options)
    {
        var (output, arguments, provider) = (new RecordedOutput(), new CommandArguments(["undo", .. options]), world.CreateServices(script));
        var progress = Make<ProgressLog>();
        var worker = Make<RunWorker>(progress, Make<RunWatcher>(progress, new ReportPrinter(output), WatchingPace.Usual, output), arguments, new ReportPrinter(output), output);
        return Make<UndoCommand>(Make<RunFinder>(arguments), Make<WorkerStopper>(), worker, arguments).Execute(CancellationToken.None);

        T Make<T>(params object[] parts) => ActivatorUtilities.CreateInstance<T>(provider, parts);
    }
}
