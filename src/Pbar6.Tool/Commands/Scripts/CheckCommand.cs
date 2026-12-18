using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class CheckCommand(ScriptCatalog catalog, ProjectRunner runner, ICommandOutput output, ILogger<CheckCommand> logger) : INamedCommand
{
    public static string Name => "check";

    public static string Description => "Checks the settings of every place, compiles every script and checks its description. Meant for pull requests";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var problems = 0;
        foreach (var place in SettingsFiles.ListPlaces(catalog.Repository.Path)) problems += Report($"settings of {place}", FindProblemInSettings(place));
        foreach (var script in catalog.FindAll()) problems += Report(script.Name, await FindProblem(script));
        return problems == 0 ? ExitCode.Success : ExitCode.Problem;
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

    private async Task<string?> FindProblem(ScriptFolder script)
    {
        if (script.Description is not { IsComplete: true }) return $"{ScriptDescription.FileName} needs a description and an owner";
        try
        {
            await runner.Build(script.ProjectPath);
            return null;
        }
        catch (UserDecisionNeededException problem)
        {
            return problem.Message;
        }
    }
}
