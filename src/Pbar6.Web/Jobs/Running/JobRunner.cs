using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;

namespace Pbar6.Web.Jobs.Running;

public sealed class JobRunner(ProjectRunner projects, RepositoryFolder repository, ILogger<JobRunner> logger)
{
    private static readonly string ToolProgram = Path.Combine(AppContext.BaseDirectory, "Pbar6.Tool.dll");

    public async Task<int> Run(JobProgram program, Action<string, bool> show, CancellationToken stopping)
    {
        try
        {
            if (program.ProjectPath is not { } project) return await ProcessWatcher.Watch(DotnetProcess.Describe(repository, [ToolProgram, .. program.Words]), program.Place, program.LogFormat, show, stopping);
            await projects.Prepare(project);
            return await projects.Start(project, program.Words, start => ProcessWatcher.Watch(start, program.Place, program.LogFormat, show, stopping));
        }
        catch (Exception problem) when (KnownProblem.Includes(problem))
        {
            show(KnownProblem.Describe(problem), true);
        }
        catch (Exception problem)
        {
            logger.LogError(problem, "A command could not be started");
            show($"The command could not be started: {problem.Message}", true);
        }
        return ExitCode.Problem;
    }
}
