using System.Security.Cryptography;
using System.Text;
using Pbar6.Core.Problems;
using Pbar6.Tool.Repository;

namespace Pbar6.Web.Scripts;

public sealed class ScriptLibrary(ScriptCatalog catalog, ScriptVersions versions)
{
    private const string MainFile = "Program.cs";
    private const string CodePattern = "*.cs";

    private static readonly UTF8Encoding WithoutMark = new(false);

    public IReadOnlyList<ScriptView> ReadAll() => catalog.FindAll().Select(Describe).ToList();

    public ScriptView Read(string name) => Describe(catalog.Get(name));

    public IReadOnlyList<ScriptFile> ReadFiles(string name)
    {
        var folder = catalog.Get(name).Path;
        return Directory.GetFiles(folder, CodePattern).OrderBy(path => Path.GetFileName(path) != MainFile).ThenBy(path => path, StringComparer.Ordinal).Append(Path.Combine(folder, "script.json")).Where(File.Exists).Select(ReadFile).ToList();
    }

    public ScriptFile Save(string name, string file, string content, string versionBefore)
    {
        var known = ReadFiles(name).FirstOrDefault(existing => existing.Name == file) ?? throw new UserDecisionNeededException($"The script {name} has no file {file}.");
        if (known.Version != versionBefore) throw new UserDecisionNeededException($"{file} was changed by somebody else in the meantime. Copy your text, load the page again, and put your change in.");
        var path = Path.Combine(catalog.Get(name).Path, file);
        File.WriteAllText(path, content.ReplaceLineEndings("\n"), WithoutMark);
        return ReadFile(path);
    }

    private ScriptView Describe(ScriptFolder script) => new(
        script.Name, FindKind(script), script.Description?.Description ?? "", script.Description?.Owner ?? "", script.Description?.Variants?.Keys.ToList() ?? [],
        HasDates(ReadCode(script)), Directory.GetFiles(script.Path).Max(File.GetLastWriteTimeUtc), versions.Find(script.Name));

    private static ScriptKind FindKind(ScriptFolder script)
    {
        var code = ReadCode(script);
        return code.Contains("Hermeticity.") ? ScriptKind.Check : code.Contains("MessageStore.") ? ScriptKind.Store : ScriptKind.Reflow;
    }

    private static bool HasDates(string code) => code.Contains(".DateField(") || code.Contains("From(Index(") || code.Contains("From(Index<") || code.Contains(".Stored<") || code.Contains(" date: ");

    private static string ReadCode(ScriptFolder script)
    {
        var path = Path.Combine(script.Path, MainFile);
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    private static ScriptFile ReadFile(string path)
    {
        var content = File.ReadAllText(path);
        return new ScriptFile(Path.GetFileName(path), content, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))));
    }
}
