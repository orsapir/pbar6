using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Templates;
using Pbar6.Tool.Templates.Choosers;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class NewCommand(ScriptCatalog catalog, ScriptTemplates templates, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "new";

    public static string Description => "Creates a script folder: pbar new NAME --table DB/TABLE [--join DB/TABLE]... --index INDEX (or --topic TOPIC), or --index INDEX --ask API/PATH, or --dataset NAME, or --copy OTHER-INDEX --index INDEX, or --copy OTHER-DB/TABLE --table DB/TABLE. With --compare instead of --copy, it is a check that only compares";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var name = arguments.RequireWord(0, "a name for the script");
        var script = catalog.DescribeNew(name);
        var files = await templates.CreateFiles(name, new ScriptDescription(arguments.Find("about") ?? "", arguments.Find("owner") ?? Environment.UserName), arguments);

        Directory.CreateDirectory(script.Path);
        foreach (var (fileName, content) in files) await File.WriteAllTextAsync(Path.Combine(script.Path, fileName), content, cancellation);
        output.Show($"Created scripts/{name}. Look at Program.cs, then run: pbar {name} {(arguments.Has(CompareChooser.Option) ? "diffs --from DATE --until DATE" : "try")}");
        return ExitCode.Success;
    }
}
