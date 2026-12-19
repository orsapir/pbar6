using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Web.Hosting;
using Pbar6.Web.Jobs.Contracts;
using Pbar6.Web.Jobs.Running;

namespace Pbar6.Web.Jobs;

public sealed class JobCatalog(JobPlanner planner, JobRunner runner, WebSettings settings, ILogger<JobCatalog> logger) : IHostedService
{
    private const int MostFinishedJobs = 100;

    private static readonly TimeSpan LongestGoodbye = TimeSpan.FromSeconds(20);

    private readonly ConcurrentDictionary<string, (Job Job, Task Work)> jobs = [];
    private readonly SemaphoreSlim slots = new(settings.MostJobsAtOnce);

    public JobView Start(JobRequest request, string person)
    {
        return Start(request, planner.Plan(request, person), person, Task.FromResult(true)).Job.Describe();
    }

    public IReadOnlyList<JobView> StartSafeSteps(StepsRequest steps, string person)
    {
        var plans = planner.PlanSafeSteps(steps, person);
        var started = new List<JobView>();
        var before = Task.FromResult(true);
        foreach (var (request, program) in plans)
        {
            var (job, work) = Start(request, program, person, before);
            started.Add(job.Describe());
            before = EndsWell(job, work);
        }
        return started;
    }

    public IReadOnlyList<JobView> ReadAll() => jobs.Values.Select(entry => entry.Job.Describe()).OrderByDescending(job => job.StartedAt).ToList();

    public Job Get(string id) => jobs.TryGetValue(id, out var entry) ? entry.Job : throw new UserDecisionNeededException("This command is not in the list any more.");

    public void Stop(string id, string person)
    {
        var job = Get(id);
        logger.LogInformation("{Person} stopped {Title}", person, job.Describe().Title);
        job.Stop();
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        var active = jobs.Values.Where(entry => entry.Job.IsActive).ToList();
        foreach (var (job, _) in active) job.Stop();
        return Task.WhenAny(Task.WhenAll(active.Select(entry => entry.Work)), Task.Delay(LongestGoodbye, CancellationToken.None));
    }

    private (Job Job, Task Work) Start(JobRequest request, JobProgram program, string person, Task<bool> before)
    {
        var job = new Job(string.Join(' ', new[] { request.Script, request.Command }.OfType<string>()), request, person);
        logger.LogInformation("{Person} started {Words} on {Place}", person, string.Join(' ', program.Words.Prepend(request.Script ?? "pbar")), request.Place);
        var entry = jobs[job.Id] = (job, Work(job, program, before));
        ForgetOldest();
        return entry;
    }

    private static async Task<bool> EndsWell(Job job, Task work)
    {
        await work;
        return job.Describe().State == JobState.Succeeded;
    }

    private async Task Work(Job job, JobProgram program, Task<bool> before)
    {
        await Task.Yield();
        if (!await before)
        {
            job.Add("An earlier step did not end well, so this one was not started.", true);
            job.Stop();
            job.End(ExitCode.Stopped);
            return;
        }
        try
        {
            await slots.WaitAsync(job.Stopping);
        }
        catch (OperationCanceledException)
        {
            job.End(0);
            return;
        }
        try
        {
            job.Start();
            job.End(await runner.Run(program, job.Add, job.Stopping));
        }
        finally
        {
            slots.Release();
        }
    }

    private void ForgetOldest()
    {
        foreach (var (id, _) in jobs.Where(entry => !entry.Value.Job.IsActive).OrderByDescending(entry => entry.Value.Job.StartedAt).Skip(MostFinishedJobs).ToList())
            if (jobs.TryRemove(id, out var removed)) removed.Job.Dispose();
    }
}
