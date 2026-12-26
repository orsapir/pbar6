using System.Text.RegularExpressions;
using Pbar6.Tests.Running;
using Pbar6.Tool.Repository;

namespace Pbar6.Tests.Suites.Project;

public static partial class DocumentTests
{
    private static readonly string Root = RepositoryFolder.Find(Environment.CurrentDirectory).Path;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("Claude Code and people find every page", EveryPageIsOnTheMap),
        new("every link in the documents leads to a page and a heading", LinksLeadSomewhere),
        new("the page about the inside of pbar names every part, and only classes that exist", InsideIsDescribed),
    ];

    private static Task EveryPageIsOnTheMap()
    {
        foreach (var map in new[] { "CLAUDE.md", "README.md" })
        {
            var text = Read(map);
            var missing = Directory.GetFiles(Path.Combine(Root, "docs"), "*.md").Select(file => $"docs/{Path.GetFileName(file)}").Where(page => !text.Contains(page)).ToList();
            Expect.That(missing.Count == 0, $"{map} to name {string.Join(", ", missing)}");
        }
        return Task.CompletedTask;
    }

    private static Task LinksLeadSomewhere()
    {
        var pages = Directory.GetFiles(Path.Combine(Root, "docs"), "*.md").Append(Path.Combine(Root, "README.md")).Append(Path.Combine(Root, "company", "README.md"));
        var broken = (from page in pages
                      from Match link in Link().Matches(File.ReadAllText(page))
                      let target = link.Groups[1].Length == 0 ? page : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, link.Groups[1].Value))
                      where !File.Exists(target) && !Directory.Exists(target) || link.Groups[2].Length > 0 && !ReadAnchors(target).Contains(link.Groups[2].Value)
                      select $"{link.Value} in {Path.GetRelativePath(Root, page)}").ToList();
        Expect.That(broken.Count == 0, $"only links that lead somewhere, but there is {string.Join(", ", broken)}");
        return Task.CompletedTask;
    }

    private static Task InsideIsDescribed()
    {
        var text = Read(Path.Combine("docs", "how-it-works.md"));
        var parts = Directory.GetDirectories(Path.Combine(Root, "src")).Where(folder => Directory.GetFiles(folder, "*.csproj").Length > 0).Select(folder => $"`src/{Path.GetFileName(folder)}`").Where(part => !text.Contains(part)).ToList();
        Expect.That(parts.Count == 0, $"a line about {string.Join(", ", parts)}");
        var classes = Directory.GetFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).ToHashSet();
        var unknown = ClassName().Matches(text).Select(match => match.Groups[1].Value).Where(name => !classes.Contains(name)).Distinct().ToList();
        Expect.That(unknown.Count == 0, $"only classes that exist, but there is {string.Join(", ", unknown)}");
        return Task.CompletedTask;
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(Root, file));

    private static HashSet<string> ReadAnchors(string page) => File.ReadLines(page).Where(line => line.StartsWith('#')).Select(line => NoAnchor().Replace(line.TrimStart('#').Trim().ToLowerInvariant(), "").Replace(' ', '-')).ToHashSet();

    [GeneratedRegex(@"\]\((?!https?:)([^)#\s]*)(?:#([^)\s]+))?\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"`([A-Z][a-z]+(?:[A-Z][a-z]+)*)`")]
    private static partial Regex ClassName();

    [GeneratedRegex(@"[^\w\- ]")]
    private static partial Regex NoAnchor();
}
