using System.Diagnostics;
using System.Text;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository;

public sealed class ProjectRunner(RepositoryFolder repository)
{
    private const string HostPathVariable = "DOTNET_HOST_PATH";

    private static readonly string OutputFolder = Path.Combine("bin", "Debug", "net10.0");

    public async Task<int> Run(string projectPath, IEnumerable<string> arguments)
    {
        await Build(projectPath);
        return await RunCopy(projectPath, arguments, async start =>
        {
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            return process.ExitCode;
        });
    }

    public Task<string> ReadAnswerFile(string builtProjectPath, Func<string, IEnumerable<string>> describeArguments)
    {
        var answerFile = Path.GetTempFileName();
        return RunCopy(builtProjectPath, describeArguments(answerFile), async start =>
        {
            (start.RedirectStandardOutput, start.RedirectStandardError, start.StandardErrorEncoding) = (true, true, Encoding.UTF8);
            using var process = Process.Start(start)!;
            var problems = process.StandardError.ReadToEndAsync();
            await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            var answer = await File.ReadAllTextAsync(answerFile);
            File.Delete(answerFile);
            return answer.Length > 0 ? answer : throw new UserDecisionNeededException((await problems).Trim());
        });
    }

    private async Task<T> RunCopy<T>(string projectPath, IEnumerable<string> arguments, Func<ProcessStartInfo, Task<T>> work)
    {
        await using var copy = await TemporaryCopy.Create(Path.Combine(Path.GetDirectoryName(projectPath)!, OutputFolder));
        return await work(DescribeDotnet([Path.Combine(copy.Path, Path.GetFileNameWithoutExtension(projectPath) + ".dll"), .. arguments]));
    }

    public async Task<IReadOnlyDictionary<string, string>> FindBuildProblems(IReadOnlyList<ScriptFolder> scripts)
    {
        var problems = new Dictionary<string, string>();
        try
        {
            await Build(repository.AllScriptsProject);
        }
        catch (UserDecisionNeededException)
        {
            foreach (var script in scripts)
                try { await Build(script.ProjectPath); }
                catch (UserDecisionNeededException problem) { problems[script.Name] = problem.Message; }
        }
        return problems;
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
}
