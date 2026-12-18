using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public interface ITemplateChooser
{
    bool Fits(CommandArguments options);

    Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer);
}
