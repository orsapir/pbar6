using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class CheckCommand(ScriptCatalog catalog, ProjectRunner runner, ScriptFields fields, ICommandOutput output, ILogger<CheckCommand> logger) : INamedCommand
{
    public static string Name => "check";

    public static string Description => "Checks the settings of every place and compiles every script. With --on PLACE, it also compares the fields of every script with the real tables and indices there, and writes nothing";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var wrongPlaces = SettingsFiles.ListPlaces(catalog.Repository.Path).Where(place => Report($"settings of {place}", FindProblemInSettings(place)) > 0).ToList();
        var problems = wrongPlaces.Count;
        var scripts = catalog.FindAll();
        var buildProblems = await runner.FindBuildProblems(scripts);
        var usable = new List<ScriptFolder>();
        foreach (var script in scripts)
        {
            var problem = script.Description is { IsComplete: true } ? buildProblems.GetValueOrDefault(script.Name) : $"{ScriptDescription.FileName} needs a description and an owner";
            problems += Report(script.Name, problem);
            if (problem is null) usable.Add(script);
        }
        if (Environment.GetEnvironmentVariable(SettingsFiles.PlaceVariable) is { } chosenPlace)
        {
            if (wrongPlaces.Contains(chosenPlace)) output.Show($"No script was compared with {chosenPlace}, because its settings are wrong. Correct them first.");
            else problems += await CompareWithData(usable, chosenPlace);
        }
        return problems == 0 ? ExitCode.Success : ExitCode.Problem;
    }

    private async Task<int> CompareWithData(IReadOnlyList<ScriptFolder> scripts, string place)
    {
        output.Show($"Compared with the tables and indices of {place}:");
        var problems = 0;
        foreach (var (script, reports) in await fields.AskAll(scripts))
        {
            var wrong = reports.SelectMany(report => report.Wrong.Select(problem => $"{report.Usage} {report.Place}, {problem}".Trim(' ', ','))).ToList();
            problems += Report(script, wrong.Count == 0 ? null : string.Join("\n      ", wrong));
            foreach (var report in reports)
            {
                foreach (var remark in report.WorthALook) output.Show($"      LOOK {report.Usage} {report.Place}, {remark}");
                if (!report.WasCompared && report.Wrong.Count == 0) output.Show($"      not compared: {report.Place}");
            }
        }
        return problems;
    }

    private int Report(string subject, string? problem)
    {
        if (problem is null) output.Show($"  {subject,-28} right");
        else logger.LogError("  {Subject,-28} WRONG: {Problem}", subject, problem);
        return problem is null ? 0 : 1;
    }

    private static string? FindProblemInSettings(string place)
    {
        var current = Environment.GetEnvironmentVariable(SettingsFiles.PlaceVariable);
        try
        {
            Environment.SetEnvironmentVariable(SettingsFiles.PlaceVariable, place);
            SettingsFiles.Load();
            return null;
        }
        catch (UserDecisionNeededException problem)
        {
            return problem.Message;
        }
        finally
        {
            Environment.SetEnvironmentVariable(SettingsFiles.PlaceVariable, current);
        }
    }
}
