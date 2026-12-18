using System.Reflection;
using Pbar6.Core.Execution;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.Suites.Project;

public static class ArchitectureTests
{
    private const int MostFilesInOneDirectory = 7;

    private static readonly string[] DatabaseNames = ["Oracle", "Elastic", "Sqlite", "Kafka"];
    private static readonly string[] CodeFolders = ["src", "scripts", "tests"];
    private static readonly string[] AllowedReferences = ["System", "Microsoft.Extensions"];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the core knows no database", CoreKnowsNoDatabase),
        new("the checks do not use the planning code", ChecksDoNotUsePlanning),
        new("no code writes to the console directly", NoCodeWritesToConsole),
        new("no directory holds too many code files", DirectoriesStaySmall),
        new("no code has comments", NoCodeHasComments),
    ];

    private static Task CoreKnowsNoDatabase()
    {
        var core = typeof(ReflowEngine).Assembly;
        Expect.That(core.GetReferencedAssemblies().All(assembly => AllowedReferences.Any(allowed => assembly.Name!.StartsWith(allowed, StringComparison.Ordinal))), "the core to reference only .NET itself");
        Expect.That(core.GetTypes().All(type => !DatabaseNames.Any(name => type.FullName!.Contains(name, StringComparison.OrdinalIgnoreCase))), "no type in the core to name a database");
        return Task.CompletedTask;
    }

    private static Task ChecksDoNotUsePlanning()
    {
        var checks = typeof(ReflowEngine).Assembly.GetTypes().Where(type => type.Namespace == "Pbar6.Core.Checking");
        var used = checks.SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            .SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType));
        Expect.That(used.All(type => type.Namespace != "Pbar6.Core.Planning"), "the checks to be independent of the planning");
        return Task.CompletedTask;
    }

    private static Task NoCodeWritesToConsole()
    {
        var offenders = FindCodeFiles().Where(file => Path.GetFileName(file) != "ArchitectureTests.cs" && File.ReadAllText(file).Contains("Console.Write")).ToList();
        Expect.That(offenders.Count == 0, $"logs instead of the console in {string.Join(", ", offenders)}");
        return Task.CompletedTask;
    }

    private static Task DirectoriesStaySmall()
    {
        var crowded = FindCodeFiles().GroupBy(file => Path.GetDirectoryName(file)!).Where(group => group.Count() > MostFilesInOneDirectory).Select(group => $"{group.Key} ({group.Count()})").ToList();
        Expect.That(crowded.Count == 0, $"at most {MostFilesInOneDirectory} code files in one directory, but there is {string.Join(", ", crowded)}");
        return Task.CompletedTask;
    }

    private static Task NoCodeHasComments()
    {
        var commented = FindCodeFiles().Where(file => File.ReadLines(file).Any(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) || line.TrimStart().StartsWith("/*", StringComparison.Ordinal))).ToList();
        Expect.That(commented.Count == 0, $"code without comments in {string.Join(", ", commented)}");
        return Task.CompletedTask;
    }

    private static IEnumerable<string> FindCodeFiles() =>
        from folder in CodeFolders
        from file in Directory.GetFiles(Path.Combine(FindRepository(), folder), "*.cs", SearchOption.AllDirectories)
        let parts = file.Split(Path.DirectorySeparatorChar)
        where !parts.Contains("bin") && !parts.Contains("obj")
        select file;

    private static string FindRepository()
    {
        for (var folder = new DirectoryInfo(Environment.CurrentDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "Pbar6.slnx"))) return folder.FullName;
        throw new TestFailedException("the tests must run inside the repository");
    }
}
