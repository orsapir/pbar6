using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class FieldsCommand(ScriptCatalog catalog, ProjectRunner runner, ScriptFields fields, CommandArguments arguments, ICommandOutput output, ILogger<FieldsCommand> logger) : INamedCommand
{
    public static string Name => "fields";

    public static string Description => "Shows which scripts use a table, an index or a field, before somebody changes it: pbar6 fields country";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var wanted = Simplify(arguments.RequireWord(0, "the name of a field, a table or an index"));
        var scripts = catalog.FindAll();
        var buildProblems = await runner.FindBuildProblems(scripts);
        foreach (var (script, problem) in buildProblems) logger.LogError("  {Script} could not be asked: {Problem}", script, problem);
        var answers = await fields.AskAll(scripts.Where(script => !buildProblems.ContainsKey(script.Name)), "--list");
        var found = answers.SelectMany(answer => answer.Reports.SelectMany(report => FindUses(report, wanted).Select(use => $"  {answer.Script,-32} {report.Usage,-7} {use}"))).ToList();
        foreach (var line in found) output.Show(line);
        if (found.Count == 0) output.Show("  No script names it.");
        foreach (var (script, reports) in answers)
        {
            foreach (var problem in reports.SelectMany(report => report.Wrong)) logger.LogError("  {Script} could not be asked: {Problem}", script, problem);
            foreach (var report in reports.Where(report => report.Fields.Count == 0 && report.Wrong.Count == 0)) output.Show($"  LOOK  {script} {report.Usage} whole records of {report.Place}, so look into its Program.cs");
        }
        return buildProblems.Count > 0 || answers.Any(answer => answer.Reports.Any(report => report.Wrong.Count > 0)) ? ExitCode.Problem : ExitCode.Success;
    }

    private static IEnumerable<string> FindUses(FieldReport report, string wanted)
    {
        if (Simplify(report.Place).Contains(wanted)) return [$"{report.Place}: {string.Join(", ", report.Fields)}"];
        return report.Fields.Where(field => Simplify(field) == wanted).Select(field => $"{report.Place}: {field}");
    }

    private static string Simplify(string name) => name.Replace("_", "").ToLowerInvariant();
}
