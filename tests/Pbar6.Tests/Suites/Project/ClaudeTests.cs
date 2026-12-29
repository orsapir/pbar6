using System.Text.RegularExpressions;
using Pbar6.Tests.Running;
using Pbar6.Tool.Commands.Testing;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Testing;

namespace Pbar6.Tests.Suites.Project;

public static partial class ClaudeTests
{
    private const string ChangesData = "**YOUR DATA**";

    private static readonly string Root = RepositoryFolder.Find(Environment.CurrentDirectory).Path;
    private static readonly string[] AllowedAlthoughTheyWrite = ["new", "stop", "propose"];
    private static readonly string[] AlwaysAsked = ["Bash(*pbar* --may-delete*)", "Bash(*pbar* test 10*)", "Bash(rm *)", "Bash(oc delete *)", "Bash(curl *DELETE*)", "Edit(/config/places/**)"];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("Claude can type every command of its texts in Bash", CommandsFitToBash),
        new("Claude looks without a question, and asks before every command that changes or deletes data", PermissionsFitToCommands),
    ];

    private static Task CommandsFitToBash()
    {
        var texts = Directory.GetFiles(Path.Combine(Root, ".claude", "skills"), "*.md", SearchOption.AllDirectories).Append(Path.Combine(Root, "CLAUDE.md"));
        var wrong = texts.SelectMany(file => ReadCommands(file).Where(FailsInBash).Select(command => $"{command.Text} in {Path.GetRelativePath(Root, file)}")).ToList();
        Expect.That(wrong.Count == 0, $"./pbar.cmd and company/dotnet.cmd for Claude, and .\\pbar only where the text says PowerShell, but there is {string.Join(", ", wrong)}");
        return Task.CompletedTask;
    }

    private static Task PermissionsFitToCommands()
    {
        var permissions = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, ".claude", "settings.json")))!["permissions"]!;
        var asked = permissions["ask"]!.AsArray().Select(rule => rule!.GetValue<string>()).ToList();
        var allowed = permissions["allow"]!.AsArray().Select(rule => rule!.GetValue<string>()).Where(rule => rule.StartsWith("Bash(./pbar.cmd ", StringComparison.Ordinal)).ToList();
        var commands = File.ReadLines(Path.Combine(Root, "docs", "commands.md")).Select(line => CommandRow().Match(line)).Where(row => row.Success).Select(row => (Name: row.Groups[1].Value, Changes: row.Groups[2].Value)).ToList();
        foreach (var (name, changes) in commands.Where(command => command.Changes.Contains(ChangesData)))
        {
            var option = Option().Match(changes);
            var rule = option.Success ? $"Bash(*pbar* {option.Value}*)" : $"Bash(*pbar* {name}*)";
            Expect.That(asked.Contains(rule), $"{rule} under ask, because {name} changes data");
        }
        foreach (var rule in allowed)
        {
            var parts = AllowedCommand().Match(rule).Groups;
            var (name, step) = (parts[1].Value, parts[2].Value);
            Expect.That(AllowedAlthoughTheyWrite.Contains(name) || commands.Any(command => command.Name == name && command.Changes.StartsWith("nothing", StringComparison.Ordinal)), $"only commands that read under allow, but there is {rule}");
            Expect.That(name != TestCommand.Name || step.Length == 0 || TestStep.All[int.Parse(step) - 1].OnlyLooks, $"only steps of the test that look under allow, but there is {rule}");
        }
        Expect.That(AlwaysAsked.All(asked.Contains), $"a question before anything is deleted, and before a place changes, but these are missing under ask: {string.Join(", ", AlwaysAsked.Except(asked))}");
        return Task.CompletedTask;
    }

    private static IEnumerable<WrittenCommand> ReadCommands(string file)
    {
        var block = "";
        foreach (var line in File.ReadLines(file))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) block = block.Length > 0 ? "" : line.Trim() + "?";
            else if (block == "```bash?") yield return new(line.Trim(), line);
            else if (block.Length == 0 && !line.StartsWith("description:", StringComparison.Ordinal))
                foreach (Match span in CodeSpan().Matches(line)) yield return new(span.Groups[1].Value, line);
        }
    }

    private static bool FailsInBash(WrittenCommand command) => command.Text switch
    {
        var text when text.StartsWith(@".\pbar", StringComparison.Ordinal) => !command.Line.Contains("PowerShell"),
        var text when text.StartsWith("pbar ", StringComparison.Ordinal) => text.Split(' ').Length > 2 || command.Line.Contains($"un `{text}`"),
        var text => DotnetOfTheComputer().IsMatch(text) || text.StartsWith("powershell", StringComparison.Ordinal) && text.Contains('\\'),
    };

    private sealed record WrittenCommand(string Text, string Line);

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex CodeSpan();

    [GeneratedRegex(@"^dotnet (run|build|publish|sln|test)\b")]
    private static partial Regex DotnetOfTheComputer();

    [GeneratedRegex(@"^\| `(?:pbar SCRIPT )?([a-z]+)` \|.*\| ([^|]+) \|$")]
    private static partial Regex CommandRow();

    [GeneratedRegex(@"^Bash\(\./pbar\.cmd (?:\* )?([a-z]+)(?: (\d+))?")]
    private static partial Regex AllowedCommand();

    [GeneratedRegex(@"--[a-z-]+")]
    private static partial Regex Option();
}
