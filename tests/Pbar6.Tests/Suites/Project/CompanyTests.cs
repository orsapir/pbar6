using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Tests.Running;
using Pbar6.Tool.Repository;

namespace Pbar6.Tests.Suites.Project;

public static partial class CompanyTests
{
    private static readonly string Root = RepositoryFolder.Find(Environment.CurrentDirectory).Path;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the list of packages for a closed network is complete", PackagesAreListed),
        new("no file of the project names a package source", NoSourceIsFixed),
        new("every file that a skill names exists", SkillsNameRealFiles),
        new("a computer without SQLite gets a clear message", MissingLibraryIsExplained),
        new("a part of the tests can be chosen with a variable", PartComesFromVariable),
    ];

    private static Task PackagesAreListed()
    {
        var used = Directory.GetFiles(Root, "project.assets.json", SearchOption.AllDirectories).Where(file => !file.Contains("pbar6-for-work")).SelectMany(ReadPackages).Distinct().Order(StringComparer.Ordinal);
        var listed = File.ReadLines(Path.Combine(Root, "company", "packages.txt")).Where(line => line.Length > 0).Order(StringComparer.Ordinal);
        var isWrittenForThis = Environment.Version.Major == 10 && !File.Exists(Path.Combine(Root, "company", "company.props"));
        if (isWrittenForThis) Expect.Equal(string.Join(", ", used), string.Join(", ", listed), "packages in company/packages.txt, which company/pack.ps1 writes");
        return Task.CompletedTask;
    }

    private static Task NoSourceIsFixed()
    {
        var fixedSources = Directory.GetFiles(Root, "*.*proj", SearchOption.AllDirectories).Concat(Directory.GetFiles(Root, "Directory.Build.*")).Where(file => File.ReadAllText(file).Contains("RestoreSources", StringComparison.OrdinalIgnoreCase)).ToList();
        Expect.That(fixedSources.Count == 0, $"package sources only in nuget.config, not in {string.Join(", ", fixedSources)}");
        return Task.CompletedTask;
    }

    private static Task SkillsNameRealFiles()
    {
        var skills = Path.Combine(Root, ".claude", "skills");
        var missing = (from file in Directory.GetFiles(skills, "*.md", SearchOption.AllDirectories)
                       from Match match in NamedFile().Matches(File.ReadAllText(file))
                       let name = match.Groups[1].Value.Replace('\\', '/')
                       where !File.Exists(Path.Combine(Root, name)) && !File.Exists(Path.Combine(Path.GetDirectoryName(file)!, name)) && !WrittenAtWork(name) && !name.Contains("PLACE")
                       select $"{name} in {Path.GetRelativePath(skills, file)}").Distinct().ToList();
        Expect.That(missing.Count == 0, $"only files that exist, but there is {string.Join(", ", missing)}");
        return Task.CompletedTask;
    }

    private static Task MissingLibraryIsExplained()
    {
        try { SqliteLibrary.Load(["no-such-library.so.0"]); }
        catch (UserDecisionNeededException problem)
        {
            Expect.That(problem.Message.Contains("no-such-library.so.0") && problem.Message.Contains("image"), "the message to name the library and the image");
            return Task.CompletedTask;
        }
        throw new TestFailedException("a missing library has to be explained");
    }

    private static Task PartComesFromVariable()
    {
        Expect.Equal("--part 2/4", string.Join(' ', TestSelection.ReadWords([], "2/4")), "words from the variable");
        Expect.Equal("dates", string.Join(' ', TestSelection.ReadWords(["dates"], "2/4")), "words of a person");
        return Task.CompletedTask;
    }

    private static IEnumerable<string> ReadPackages(string file) =>
        from library in JsonNode.Parse(File.ReadAllText(file))!["libraries"]!.AsObject()
        where library.Value!["type"]!.GetValue<string>() == "package"
        select library.Key.Replace('/', ' ');

    private static bool WrittenAtWork(string name) => name.StartsWith("company/", StringComparison.Ordinal) && !name.StartsWith("company/templates/", StringComparison.Ordinal) && !name.EndsWith(".ps1", StringComparison.Ordinal);

    [GeneratedRegex(@"((?:company|docs|deploy|src|stages|config|tests)[/\\][A-Za-z0-9_./\\-]+\.(?:md|ps1|props|yaml|yml|json|config|cs))\b")]
    private static partial Regex NamedFile();
}
