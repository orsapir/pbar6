using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.MadeUp;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Hosting;
using Pbar6.Scripting.Variants;
using Pbar6.Sql.Storage;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Commands.Testing;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;
using Pbar6.Tool.Schedules;
using Pbar6.Tool.Testing;

namespace Pbar6.Tests.Suites.SelfTest;

public static class SmallStepTests
{
    private const string Production = "never runs in production";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the test lists its small steps, and starts nothing by itself", ListStartsNothing),
        new("the test never runs in production", NothingRunsInProduction),
        new("a step of the test says what it touches, if it passed, and what comes next", StepExplainsItself),
        new("the test puts away only what it added, and only when somebody says so", OnlyOwnThingsAreDeleted),
    ];

    private static async Task ListStartsNothing()
    {
        await using var world = await TestWorld.Create(5);
        var (shown, exitCode) = await Do(world, isProduction: false);
        Expect.Equal(ExitCode.Success, exitCode, "exit code");
        foreach (var step in TestStep.All) Expect.That(shown.Contains(step.Title) && shown.Contains(step.Touches), $"'{step.Title}' and what it touches, but it shows: {shown}");
        Expect.That(shown.Contains("Nothing was started") && shown.Contains("pbar test 1 --on "), $"the first step to type, but it shows: {shown}");
        Expect.That(TestStep.All.Take(4).All(step => step.OnlyLooks), "the first steps only to look");
        Expect.Equal(0, (await new ScheduleStore(world.OrderDatabase).ReadAll(CancellationToken.None)).Count, "schedules");
    }

    private static async Task NothingRunsInProduction()
    {
        await using var world = await TestWorld.Create(5);
        foreach (var words in new string[][] { [], ["1"], ["7"], ["all"], ["11", "--may-delete"] })
            Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Do(world, isProduction: true, words))).Message.Contains(Production), $"'test {string.Join(' ', words)}' to be refused in production");
        Expect.Equal(0, (await new ScheduleStore(world.OrderDatabase).ReadAll(CancellationToken.None)).Count, "schedules");
    }

    private static async Task StepExplainsItself()
    {
        await using var world = await TestWorld.Create(5);
        var (shown, exitCode) = await Do(world, isProduction: false, "2");
        Expect.Equal(ExitCode.Success, exitCode, "exit code");
        foreach (var part in new[] { "Step 2 of 11", "only looks", "PASSED. PBAR6_TASKS and PBAR6_MEMORY are there", "Next, step 3", "pbar test 3 --on " }) Expect.That(shown.Contains(part), $"'{part}', but it shows: {shown}");
        await world.ExecuteSql("drop table PBAR6_TASKS");
        (shown, exitCode) = await Do(world, isProduction: false, "2");
        Expect.That(exitCode == ExitCode.Problem && shown.Contains("DID NOT PASS. PBAR6_TASKS is missing") && shown.Contains("pbar init --create") && !shown.Contains("Next, step"), $"what is missing and what to do, but it shows: {shown}");
        foreach (var word in new[] { "0", "12", "run" }) await Expect.Throws<UserDecisionNeededException>(() => Do(world, isProduction: false, word));
    }

    private static async Task OnlyOwnThingsAreDeleted()
    {
        await using var world = await TestWorld.Create(5);
        var (schedules, notes) = (new ScheduleStore(world.OrderDatabase), new NotesTarget(world.OrderDatabase));
        await schedules.Add("orders-fix", null, new Rhythm(60, null, null, null), 24, "Dana", CancellationToken.None);
        await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        Expect.That((await Do(world, isProduction: false, "7")).Shown.Contains("PASSED"), "a schedule to be added");
        Expect.That((await Do(world, isProduction: false, "7")).Shown.Contains("from an earlier test"), "no second schedule");
        await notes.WriteUnchanged([RecordChange.Add("29", new JsonObject { ["note"] = "one" })], CancellationToken.None);

        var (shown, exitCode) = await Do(world, isProduction: false, "11");
        Expect.That(exitCode == ExitCode.NeedsDecision && shown.Contains("YOUR DECISION") && shown.Contains("1 made-up records and 1 schedule") && shown.Contains("--may-delete"), $"a question, but it shows: {shown}");
        Expect.Equal((2, 1L), ((await schedules.ReadAll(CancellationToken.None)).Count, await notes.Count(CancellationToken.None)), "schedules and notes before somebody said yes");

        Expect.Equal(ExitCode.Success, (await Do(world, isProduction: false, "11", "--may-delete")).ExitCode, "exit code after the yes");
        Expect.Equal(("orders-fix", 0L), ((await schedules.ReadAll(CancellationToken.None)).Single().Script, await notes.Count(CancellationToken.None)), "what is left");
        Expect.That(await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None) is not null, "the runs of other scripts to stay");
        Expect.That((await Do(world, isProduction: false, "11")).Shown.Contains("Nothing is left"), "nothing to put away twice");
    }

    private static async Task<(string Shown, int ExitCode)> Do(TestWorld world, bool isProduction, params string[] words)
    {
        var output = new RecordedOutput();
        var arguments = new CommandArguments([TestCommand.Name, .. words]);
        var services = new ServiceCollection().AddLogging().AddDataSourceTypes().AddSqlTaskStorage(_ => world.OrderDatabase);
        services.AddSingleton(new PlatformSettings { IsProduction = isProduction, TaskStorage = "orders-db", DataSources = new Dictionary<string, DataSourceSettings>() }).AddSingleton(SourceNames.AsWritten).AddSingleton<DataSourceCatalog>();
        services.AddRepository(_ => RepositoryFolder.Find(Environment.CurrentDirectory));
        services.AddSingleton<ICommandOutput>(output).AddSingleton(arguments).AddSingleton(TimeProvider.System);
        services.AddSingleton(new ScheduleStore(world.OrderDatabase)).AddSingleton(new NotesTarget(world.OrderDatabase));
        services.AddSingleton<TestWorker>().AddSingleton<RunTest>().AddSingleton<ScheduleTest>().AddSingleton<TestLeftovers>().AddSingleton<TestSteps>().AddSingleton<TestCommand>();
        await using var provider = services.BuildServiceProvider();
        var exitCode = await provider.GetRequiredService<TestCommand>().Execute(CancellationToken.None);
        return (string.Join('\n', output.Lines), exitCode);
    }
}
