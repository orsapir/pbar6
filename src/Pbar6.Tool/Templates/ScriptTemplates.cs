using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Templates.Choosers;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates;

public sealed class ScriptTemplates(TableDescriber describer)
{
    private static readonly IReadOnlyList<ITemplateChooser> Choosers = [new CompareChooser(), new CopyChooser(), new JoinedTablesChooser(), new IndexApisChooser(), new DatasetChooser()];

    public async Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(string name, ScriptDescription description, CommandArguments arguments)
    {
        var chooser = Choosers.FirstOrDefault(candidate => candidate.Fits(arguments)) ?? throw new UserDecisionNeededException("Choose what the script reads and what it changes: a table and an index or topic, an index and its APIs, a dataset, a copy, or a comparison.");
        return [.. await chooser.CreateFiles(arguments, describer), ($"{name}.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"), (ScriptDescription.FileName, description.ToJson())];
    }
}
