using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Commands.Running.Starting;

public sealed class DeployAdvice(PlatformSettings settings, ExecutionSettings execution, CommandStarter starter, AssembledScript assembled, CommandArguments arguments, ICommandOutput output)
{
    public void ShowBeforeRun(long tasks) => Show(tasks, "OpenShift is better for that. Claude Code suggests it to the person, who decides:", [.. DescribeDates(), .. arguments.Has(RunSize.AcceptOption) ? [$"--{RunSize.AcceptOption}"] : Array.Empty<string>(), "--full"]);

    public void ShowAtStart(RunInfo run)
    {
        if (run.IsActive && !arguments.Has("remote")) Show((run.RecordCount + execution.RecordsPerChunk - 1) / execution.RecordsPerChunk, "OpenShift can go on with this run at any time. Commit the script first, then:", [$"--name {run.Name}"]);
    }

    private void Show(long tasks, string suggestion, IReadOnlyList<string> words)
    {
        if (tasks <= execution.DeployAboveTasks || starter.IsPagesOrPod) return;
        output.Show($"{tasks:N0} tasks are a lot for one computer. {(settings.OpenShift is null ? "OpenShift is better for that, but the settings of this place have no 'openShift' yet, see docs/openshift.md." : suggestion)}");
        if (settings.OpenShift is not null) output.Show($"  pbar deploy {ScriptIdentity.FindFolder(assembled.Script.Name)} run --on {SettingsFiles.CurrentPlace} {string.Join(' ', DescribeSources().Concat(words))}");
    }

    private IEnumerable<string> DescribeDates() => arguments.Has(CheckDates.EverythingOption)
        ? [$"--{CheckDates.EverythingOption}"]
        : new[] { TimeWindowChoice.FromOption, TimeWindowChoice.UntilOption }.Select(name => Describe(name, arguments.Find(name) ?? "DATE"));

    private IEnumerable<string> DescribeSources() => new[] { "variant", "use" }.SelectMany(name => arguments.FindAll(name).Select(value => Describe(name, value)));

    private static string Describe(string option, string value) => $"--{option} {(value.Contains(' ') ? $"\"{value}\"" : value)}";
}
