using System.Reflection;
using System.Text.RegularExpressions;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Commands.Scripts;
using Pbar6.Tool.Repository;

namespace Pbar6.Tests.Suites.Commands;

public static partial class CommandTests
{
    private static readonly RepositoryFolder Repository = RepositoryFolder.Find(Environment.CurrentDirectory);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("every command has a short name and says what it does", CommandsExplainThemselves),
        new("every command is registered", CommandsAreRegistered),
        new("the guide says of every command how it works and what it changes", CommandsAreInGuide),
        new("no command of the tool hides a script", CommandsHideNoScript),
        new("the command list shows every script with its owner", ListShowsScripts),
    ];

    private static Task CommandsExplainThemselves()
    {
        var unclear = FindCommands().Where(command => !ShortName().IsMatch(command.Name) || command.Description.Length < 10).Select(command => command.Type.FullName).ToList();
        Expect.That(unclear.Count == 0, $"a name of at most 12 small letters and a description in {string.Join(", ", unclear)}");
        return Task.CompletedTask;
    }

    private static Task CommandsAreRegistered()
    {
        var code = ReadAll(Path.Combine(Repository.Path, "src"), "*.cs");
        var forgotten = FindCommands().Where(command => !code.Contains($"Command<{command.Type.Name}>(")).Select(command => command.Type.FullName).ToList();
        Expect.That(forgotten.Count == 0, $"services.AddCommand for {string.Join(", ", forgotten)}");
        return Task.CompletedTask;
    }

    private static Task CommandsAreInGuide()
    {
        var explained = File.ReadLines(Path.Combine(Repository.Path, "docs", "commands.md")).Select(line => GuideLine().Match(line)).Where(match => match.Success).Select(match => match.Groups["name"].Value).ToList();
        var missing = FindCommands().GroupBy(command => command.Name).Where(commands => explained.Count(name => name == commands.Key) < commands.Count()).Select(commands => commands.Key).ToList();
        Expect.That(missing.Count == 0, $"a line in docs/commands.md that says how it works and what it changes for {string.Join(", ", missing)}");
        return Task.CompletedTask;
    }

    private static Task CommandsHideNoScript()
    {
        var scripts = new ScriptCatalog(Repository).FindAll().Select(script => script.Name);
        var hidden = scripts.Intersect(FindCommands().Where(command => command.Type.Assembly == typeof(ListCommand).Assembly).Select(command => command.Name)).ToList();
        Expect.That(hidden.Count == 0, $"another name for the command or the script {string.Join(", ", hidden)}");
        return Task.CompletedTask;
    }

    private static async Task ListShowsScripts()
    {
        var output = new RecordedOutput();
        var exitCode = await new ListCommand(new ScriptCatalog(Repository), output).Execute(CancellationToken.None);
        Expect.Equal(ExitCode.Success, exitCode, "exit code");
        Expect.That(output.Lines.Any(line => line.Contains("orders-details") && line.Contains("(platform team)")), $"orders-details with its owner, but there is {string.Join("; ", output.Lines)}");
    }

    private static List<(Type Type, string Name, string Description)> FindCommands() =>
        Directory.GetFiles(AppContext.BaseDirectory, "Pbar6.*.dll").Select(Assembly.LoadFrom)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && typeof(INamedCommand).IsAssignableFrom(type) && type != typeof(RunScriptCommand))
            .Select(type => (type, ReadText(type, nameof(INamedCommand.Name)), ReadText(type, nameof(INamedCommand.Description))))
            .ToList();

    private static string ReadText(Type command, string property) => (string)command.GetProperty(property, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    private static string ReadAll(string folder, string pattern) => string.Concat(Directory.GetFiles(folder, pattern, SearchOption.AllDirectories).Where(file => !file.Split(Path.DirectorySeparatorChar).Contains("obj")).Select(File.ReadAllText));

    [GeneratedRegex("^[a-z][a-z-]{0,11}$")]
    private static partial Regex ShortName();

    [GeneratedRegex(@"^\| `(?<name>[a-z-]+)` \| [^|]+ \| [^|]*(nothing|files|own tables|YOUR DATA)[^|]* \|$")]
    private static partial Regex GuideLine();
}
