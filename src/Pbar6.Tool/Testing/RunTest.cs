using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.DataSources;
using Pbar6.Sql.Storage;
using Pbar6.Sql.Storage.Tables;
using Pbar6.Tool.Commands.Data;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;

namespace Pbar6.Tool.Testing;

public sealed class RunTest(IServiceProvider services, ScriptCatalog scripts, ProjectRunner runner, DataSourceCatalog dataSources, PlatformSettings settings, TaskDatabase database, IRunRepository runs, IRunReports reports, TimeProvider clock)
{
    private const int Minutes = 60;

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(15);

    public async Task<TestResult> AskServers(CancellationToken cancellation)
    {
        if (await services.GetRequiredService<SourcesCommand>().Execute(cancellation) == ExitCode.Success) return new("Every server answers.");
        await dataSources.Describe(settings.TaskStorage, cancellation).WaitAsync(LongestWait, cancellation);
        return new($"Not every server answers, but {settings.TaskStorage} does, and this test needs only that one. Before you use a script of your own, look at the lines with NO.");
    }

    public async Task<TestResult> FindTables(CancellationToken cancellation)
    {
        var tables = TaskTables.ForRuns(database.Database);
        var missing = await tables.FindMissing(cancellation);
        if (missing.Count == 0) return new($"{string.Join(" and ", tables.Tables.Select(table => table.Name))} are there, in {settings.TaskStorage}.");
        throw new UserDecisionNeededException($"""
            {string.Join(" and ", missing.Select(part => part.Name))} is missing in {settings.TaskStorage}. pbar never creates anything by itself.
            This shows what it would create: pbar init --on {SettingsFiles.CurrentPlace}
            When a person said yes, this creates it: pbar init --create --on {SettingsFiles.CurrentPlace}
            After that, do this step again.
            """);
    }

    public async Task<TestResult> Look(CancellationToken cancellation)
    {
        await Require(["try", "--records", "3", .. LastHour()]);
        return new("This is what a run would write. Nothing was changed.");
    }

    public async Task<TestResult> PlayCrashes(CancellationToken cancellation)
    {
        await Require(["simulate", .. LastHour()]);
        return new("Every played crash ended with the right data. Nothing was changed.");
    }

    public async Task<TestResult> Run(CancellationToken cancellation)
    {
        var report = await Require(LastHour(), cancellation);
        var work = report.CountsOf(RunPhase.Work);
        if (work.Read != Minutes) throw new UserDecisionNeededException($"It read {work.Read} records instead of {Minutes}.");
        return new(work.Written > 0
            ? $"{work.Read} made-up records were read, {work.Written} were written, and all of them were read again to check them."
            : $"{work.Read} made-up records were read. All of them were there already from an earlier test, so nothing had to be written.");
    }

    public async Task<TestResult> RunAgain(CancellationToken cancellation)
    {
        var before = await runs.FindNewest(TestSteps.Script, cancellation) ?? throw new UserDecisionNeededException("There is no run yet. Do step 5 first.");
        var written = (await Require(["--new", .. Describe(before.Window)], cancellation)).CountsOf(RunPhase.Work).Written;
        return written == 0 ? new("The same dates once more, and nothing was written. So a run can be repeated without harm.") : throw new UserDecisionNeededException($"{written} records were written a second time, and that must not happen.");
    }

    public async Task<TestResult> Deploy(CancellationToken cancellation)
    {
        if (settings.OpenShift is null) return new($"Left out, because config/places/{SettingsFiles.CurrentPlace}.json does not say where OpenShift is. That is right when you do not use it.");
        var start = DotnetProcess.Describe(scripts.Repository, [Path.Combine(AppContext.BaseDirectory, "Pbar6.Tool.dll"), "deploy", TestSteps.Script, "run", .. LastHour()]);
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync(cancellation);
        return process.ExitCode == ExitCode.Success
            ? new("OpenShift got the job. When the text above says 'It is done', it also ran. Otherwise look a bit later with the command for its log.")
            : throw new UserDecisionNeededException("The text above says why. The most usual reasons are in .claude/skills/set-up-company/stages/6-openshift.md");
    }

    private async Task<RunReport> Require(IEnumerable<string> words, CancellationToken cancellation)
    {
        var name = $"{TestSteps.Script}-{clock.GetUtcNow():yyyyMMdd-HHmmss-fff}";
        await Require(["run", "--name", name, .. words]);
        return await reports.Create((await runs.FindByName(name, cancellation))!.Id, cancellation);
    }

    private async Task Require(IEnumerable<string> words)
    {
        var exitCode = await runner.Run(scripts.Get(TestSteps.Script).ProjectPath, words);
        if (exitCode != ExitCode.Success) throw new UserDecisionNeededException("The text above says why.");
    }

    private IEnumerable<string> LastHour()
    {
        var until = clock.GetUtcNow().ToUnixTimeSeconds() / 60 * 60;
        return Describe(new TimeWindow(DateTimeOffset.FromUnixTimeSeconds(until).AddMinutes(-Minutes), DateTimeOffset.FromUnixTimeSeconds(until)));
    }

    private static IEnumerable<string> Describe(TimeWindow window) => ["--from", $"{window.From!.Value.ToUnixTimeMilliseconds()}", "--until", $"{window.Until!.Value.ToUnixTimeMilliseconds()}"];
}
