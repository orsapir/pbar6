using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Variants;
using Pbar6.Tool.Commands.Scripts;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Templates;
using Pbar6.Tool.Templates.Tables;
using Pbar6.Web.Commands;
using Pbar6.Web.Hosting;
using Pbar6.Web.Places;

namespace Pbar6.Web.Scripts.Drafts;

public sealed partial class DraftWriter(CommandCatalog commands, ScriptCatalog catalog, PlaceCatalog places, WebSettings settings)
{
    private static readonly UTF8Encoding WithoutMark = new(false);

    public async Task<Draft> Write(DraftRequest request, string person)
    {
        var arguments = new CommandArguments([NewCommand.Name, .. new CommandInputs(request.Inputs).ToWords(commands.Find(null, NewCommand.Name))]);
        var name = EnsureNewName(arguments.RequireWord(0, "a name for the script"));
        var templates = new ScriptTemplates(ActivatorUtilities.CreateInstance<TableDescriber>(places.Open(request.Place)));
        var files = await templates.CreateFiles(name, new ScriptDescription(arguments.Find("about") ?? "", person), arguments);
        return new Draft(name, files.Select(file => new DraftFile(file.FileName, file.Content)).ToList());
    }

    public byte[] Pack(Draft draft)
    {
        EnsureFileNames(draft);
        using var packed = new MemoryStream();
        using (var archive = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var file in draft.Files)
            {
                using var writer = new StreamWriter(archive.CreateEntry(DescribePath(draft, file)).Open(), WithoutMark);
                writer.Write(file.Content);
            }
        return packed.ToArray();
    }

    public void Save(Draft draft)
    {
        if (settings.IsDeployed) throw new UserDecisionNeededException("A new script needs a merge request. Download it instead.");
        EnsureFileNames(draft);
        var folder = catalog.DescribeNew(EnsureNewName(draft.Name)).Path;
        Directory.CreateDirectory(folder);
        foreach (var file in draft.Files) File.WriteAllText(Path.Combine(folder, file.Name), file.Content.ReplaceLineEndings("\n"), WithoutMark);
    }

    public void EnsureCanBeAdded(Draft draft)
    {
        EnsureFileNames(draft);
        EnsureNewName(draft.Name);
    }

    public static string DescribePath(Draft draft, DraftFile file) => $"scripts/{draft.Name}/{file.Name}";

    private string EnsureNewName(string name)
    {
        if (!ScriptName().IsMatch(name)) throw new UserDecisionNeededException("The name needs 3 to 50 small letters, numbers or hyphens, and starts with a letter. For example orders-currency.");
        if (commands.Tool.Any(command => command.Name == name)) throw new UserDecisionNeededException($"'{name}' is a command of pbar. Choose another name.");
        return catalog.DescribeNew(name).Name;
    }

    private static void EnsureFileNames(Draft draft)
    {
        if (!ScriptName().IsMatch(draft.Name) || draft.Files.Any(file => !FileName().IsMatch(file.Name))) throw new UserDecisionNeededException("A file of this script has a name that can't be used.");
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{2,49}$")]
    private static partial Regex ScriptName();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]*(\.[A-Za-z0-9_-]+)*\.(cs|json|csproj)$")]
    private static partial Regex FileName();
}
