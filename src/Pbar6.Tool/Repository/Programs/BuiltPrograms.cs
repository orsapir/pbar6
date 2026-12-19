using System.Diagnostics;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository.Programs;

public sealed class BuiltPrograms(RepositoryFolder repository) : IProgramSource
{
    private static readonly string OutputFolder = Path.Combine("bin", "Debug", "net10.0");

    private readonly SemaphoreSlim building = new(1);

    public async Task Prepare(string projectPath)
    {
        await building.WaitAsync();
        try
        {
            var start = DotnetProcess.Describe(repository, ["build", projectPath, "--nologo", "--verbosity", "quiet"]);
            (start.RedirectStandardOutput, start.CreateNoWindow) = (true, true);
            using var process = Process.Start(start)!;
            var messages = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (process.ExitCode != 0) throw new UserDecisionNeededException($"{messages.Trim()}\n{Path.GetFileNameWithoutExtension(projectPath)} does not compile.");
        }
        finally
        {
            building.Release();
        }
    }

    public async Task<T> Use<T>(string projectPath, Func<string, Task<T>> work)
    {
        await using var copy = await TemporaryCopy.Create(Path.Combine(Path.GetDirectoryName(projectPath)!, OutputFolder));
        return await work(Path.Combine(copy.Path, Path.GetFileNameWithoutExtension(projectPath) + ".dll"));
    }
}
