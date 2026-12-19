using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Previewing;

public sealed class FieldsCommand(UsedData data, FieldInspector inspector, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "fields";

    public static string Description => "Shows every field that the script reads or writes, and compares it with the real tables and indices. Options: --list to ask no database, --json FILE";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var uses = arguments.Has("list") ? data.Uses.Select(use => new InspectedUse(use, false, [])).ToList() : await inspector.Inspect(cancellation);
        var reports = uses.Select(FieldReport.Describe).ToList();
        if (arguments.Find("json") is { } file) await File.WriteAllTextAsync(file, JsonSerializer.Serialize(reports), cancellation);
        foreach (var line in reports.SelectMany(report => report.ToLines())) output.Show(line);
        return uses.Any(use => use.IsProbablyWrong) ? ExitCode.Problem : ExitCode.Success;
    }
}
