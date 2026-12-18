using System.Diagnostics;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository;

public sealed class ProjectRunner(RepositoryFolder repository)
{
    private const string HostPathVariable = "DOTNET_HOST_PATH";

    private static readonly string OutputFolder = Path.Combine("bin", "Debug", "net10.0");

    public async Task<int> Run(string projectPath, IEnumerable<string> arguments)
    {
        await Build(projectPath);
        var copy = Directory.CreateTempSubdirectory("pbar6-");
        try
        {
            CopyFolder(new DirectoryInfo(Path.Combine(Path.GetDirectoryName(projectPath)!, OutputFolder)), copy);
            using var process = Process.Start(DescribeDotnet([Path.Combine(copy.FullName, Path.GetFileNameWithoutExtension(projectPath) + ".dll"), .. arguments]))!;
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally
        {
            copy.Delete(true);
        }
    }

    public async Task Build(string projectPath)
    {
        var start = DescribeDotnet(["build", projectPath, "--nologo", "--verbosity", "quiet"]);
        start.RedirectStandardOutput = true;
        using var process = Process.Start(start)!;
        var messages = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new UserDecisionNeededException($"{messages.Trim()}\n{Path.GetFileNameWithoutExtension(projectPath)} does not compile.");
    }

    private ProcessStartInfo DescribeDotnet(IReadOnlyCollection<string> arguments) =>
        new(Environment.GetEnvironmentVariable(HostPathVariable) ?? "dotnet", arguments) { WorkingDirectory = repository.Path };

    private static void CopyFolder(DirectoryInfo from, DirectoryInfo to)
    {
        foreach (var file in from.GetFiles()) file.CopyTo(Path.Combine(to.FullName, file.Name));
        foreach (var folder in from.GetDirectories()) CopyFolder(folder, to.CreateSubdirectory(folder.Name));
    }
}
