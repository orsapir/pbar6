using System.Diagnostics;
using System.Text;
using Pbar6.Core.Problems;
using Pbar6.Tool.Repository.Programs;

namespace Pbar6.Tool.Repository;

public sealed class ProjectRunner(RepositoryFolder repository, IProgramSource programs)
{
    public async Task<int> Run(string projectPath, IEnumerable<string> arguments)
    {
        await programs.Prepare(projectPath);
        return await Start(projectPath, arguments, async start =>
        {
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            return process.ExitCode;
        });
    }

    public Task<string> ReadAnswerFile(string preparedProjectPath, Func<string, IEnumerable<string>> describeArguments)
    {
        var answerFile = Path.GetTempFileName();
        return Start(preparedProjectPath, describeArguments(answerFile), async start =>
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

    public async Task<IReadOnlyDictionary<string, string>> FindBuildProblems(IReadOnlyList<ScriptFolder> scripts)
    {
        var problems = new Dictionary<string, string>();
        if (programs is BuiltPrograms && await CanPrepareAllAtOnce()) return problems;
        foreach (var script in scripts)
            try { await programs.Prepare(script.ProjectPath); }
            catch (UserDecisionNeededException problem) { problems[script.Name] = problem.Message; }
        return problems;
    }

    public Task Prepare(string projectPath) => programs.Prepare(projectPath);

    public Task<T> Start<T>(string projectPath, IEnumerable<string> arguments, Func<ProcessStartInfo, Task<T>> work) =>
        programs.Use(projectPath, program => work(DotnetProcess.Describe(repository, [program, .. arguments])));

    private async Task<bool> CanPrepareAllAtOnce()
    {
        try
        {
            await programs.Prepare(repository.AllScriptsProject);
            return true;
        }
        catch (UserDecisionNeededException)
        {
            return false;
        }
    }
}
