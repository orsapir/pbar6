using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Templates.Choosers;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class NewCommand(ScriptCatalog catalog, TableDescriber describer, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly IReadOnlyList<ITemplateChooser> Choosers = [new JoinedTablesChooser(), new IndexApisChooser(), new DatasetChooser()];

    public static string Name => "new";

    public static string Description => "Creates a script folder: pbar6 new NAME --table DB/TABLE [--join DB/TABLE]... --index INDEX (or --topic TOPIC), or --index INDEX --ask API/PATH, or --dataset NAME";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var name = arguments.RequireWord(0, "a name for the script");
        var script = catalog.DescribeNew(name);
        var chooser = Choosers.FirstOrDefault(candidate => candidate.Fits(arguments)) ?? throw new UserDecisionNeededException(Description);
        var files = await chooser.CreateFiles(arguments, describer);

        Directory.CreateDirectory(script.Path);
        foreach (var (fileName, content) in files.Append(($"{name}.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"))) await File.WriteAllTextAsync(Path.Combine(script.Path, fileName), content, cancellation);
        new ScriptDescription(arguments.Find("about") ?? "", arguments.Find("owner") ?? Environment.UserName).Save(script.Path);
        output.Show($"Created scripts/{name}. Look at Program.cs, then run: pbar6 {name} try");
        return ExitCode.Success;
    }
}
