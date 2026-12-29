using System.Diagnostics;
using System.Globalization;
using Pbar6.Core.Execution.Safety;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tool.Deploying.Outside;
using Pbar6.Tool.Deploying;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Deploying;

public sealed class DeployCommand(RepositoryFolder repository, ScriptCatalog catalog, LoadedSettings loaded, ICluster cluster, IScriptImages images, FirstResult firstResult, CommandArguments arguments, ICommandOutput output, TimeProvider clock) : INamedCommand
{
    private const int LettersOfScript = 30;

    public static string Name => "deploy";

    public static string Description => $"Lets OpenShift run a command of a script. Put deploy in front of the whole command: pbar deploy orders-details run --on load --from 2026-12-01 --until 2026-12-08. Options: --{DeployWish.PodsOption} NUMBER, --{DeployWish.MostHoursOption} NUMBER after which OpenShift stops it, 24 when you say nothing, --{DeployWish.LinkOption} shows the page in GitLab that does the same, --{DeployWish.FolderOption} FOLDER builds the image, writes the job into a file for a pipeline or Argo CD, and starts nothing";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => ReadWish(arguments) is { IsOnlyLink: false, Folder: null };

    public static bool MayDelete(CommandArguments arguments) => NeedsPersonInProduction(arguments) && arguments.Has(DeletePermission.Option);

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var wish = ReadWish(arguments);
        var script = catalog.Get(wish.Script);
        wish.EnsureHasTimeRange();
        var questions = PersonQuestion.List(SettingsFiles.CurrentPlace, loaded.Settings.IsProduction, wish.MayDelete);
        if (wish.IsOnlyLink) return await ShowPage(wish, questions, cancellation);
        GitLabPage.EnsureConfirmed(Environment.GetEnvironmentVariable, questions);
        var (place, company, secrets) = (OpenShiftCluster.FindPlace(loaded.Settings), CompanyPods.Read(repository), SecretNames.FindIn(loaded.Json));
        if (wish.Folder is null) await ShowMissing(secrets, place, cancellation);
        var name = $"{Shorten(wish.Script)}-{wish.Command}-{clock.GetUtcNow().ToString("yyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        var job = new JobWriter(name, wish, await images.Build(script, mustBeMerged: loaded.Settings.IsProduction, cancellation), place.Project, loaded.Json, company).Write();
        if (wish.Folder is { } folder) return WriteFiles(folder, name, job, wish, place);
        await cluster.Create(job, cancellation);
        output.Show($"OpenShift has the job {name} in the project {place.Project}.");
        var (exitCode, isOver) = await firstResult.Wait(name, cancellation);
        if (isOver) output.Show($"The log stays for {JobWriter.DaysToKeep} days: oc logs job/{name} --namespace {place.Project}");
        else ShowNextSteps(name, wish, place);
        return exitCode;
    }

    private static DeployWish ReadWish(CommandArguments arguments) => DeployWish.Read(arguments.AllAfterCommand, Environment.GetEnvironmentVariable(GitLabPage.CommandVariable));

    private static string Shorten(string script) => string.Concat(script.ToLowerInvariant().Take(LettersOfScript).Select(letter => char.IsAsciiLetterOrDigit(letter) ? letter : '-')).Trim('-');

    private async Task<int> ShowPage(DeployWish wish, IReadOnlyList<PersonQuestion> questions, CancellationToken cancellation)
    {
        var remotes = await ExternalProgram.Run(new ProcessStartInfo("git", ["remote", "-v"]) { WorkingDirectory = repository.Path }, null, cancellation);
        output.Show($"A person opens this page and presses the button. GitLab then builds the script and starts it in OpenShift:\n{GitLabPage.Describe(remotes.Output, wish, SettingsFiles.CurrentPlace)}");
        if (questions.Count > 0) output.Show($"Before that, they type this into the field {GitLabPage.ConfirmVariable} themselves: {GitLabPage.ListAnswers(questions)}");
        return ExitCode.Success;
    }

    private async Task ShowMissing(IReadOnlyList<string> secrets, OpenShiftSettings place, CancellationToken cancellation)
    {
        await cluster.EnsureMayStart(cancellation);
        foreach (var secret in await cluster.FindMissingSecrets(secrets, cancellation)) output.Show($"The project {place.Project} has no secret '{secret}'. That is only right when this script does not use it. docs/openshift.md says how a person creates it.");
    }

    private int WriteFiles(string folder, string name, IReadOnlyList<JsonObject> resources, DeployWish wish, OpenShiftSettings place)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "job.json"), new JsonObject { ["apiVersion"] = "v1", ["kind"] = "List", ["items"] = new JsonArray([.. resources]) }.ToJsonString(SettingsFiles.Format) + "\n");
        File.WriteAllText(Path.Combine(folder, "job.env"), $"PBAR_SERVER={place.Server}\nPBAR_PROJECT={place.Project}\nPBAR_JOB={name}\nPBAR_ENDS={(wish.GoesOn ? "false" : "true")}\n");
        output.Show($"Wrote {Path.Combine(folder, "job.json")} for the job {name}. Nothing was started.");
        return ExitCode.Success;
    }

    private void ShowNextSteps(string name, DeployWish wish, OpenShiftSettings place)
    {
        output.Show($$"""
            {{(wish.GoesOn ? $"It goes on for {wish.MostHours} hours. Then OpenShift ends it." : $"It ends by itself, after {wish.MostHours} hours at the latest.")}}
            Its log:    oc logs --follow job/{{name}} --namespace {{place.Project}}
            Pause it:   oc patch job {{name}} --namespace {{place.Project}} --type merge --patch 'spec: {suspend: true}'
            """);
        if (wish.Command != DeployWish.RunCommand) return;
        var run = $"--on {SettingsFiles.CurrentPlace}{(wish.GoesWholeWay ? "" : $" --name {wish.RunName ?? name}")}";
        output.Show($"""
            How far:    pbar {wish.Script} status {run}
            Stop it:    pbar {wish.Script} stop {run}
            """);
    }
}
