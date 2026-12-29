using Pbar6.Scripting.Commands.Output;
using Pbar6.Web.Jobs.Contracts;

namespace Pbar6.Web.Jobs;

public sealed class Job(string title, JobRequest request, string startedBy) : IDisposable
{
    private const int MostLines = 5_000;
    private const string StepInput = "step";

    private readonly Lock synchronization = new();
    private readonly Queue<JobLine> lines = [];
    private readonly CancellationTokenSource stopping = new();
    private JobState state = JobState.Waiting;
    private DateTimeOffset? endedAt;
    private long lastLine;

    public string Id { get; } = Guid.NewGuid().ToString("N")[..12];

    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;

    public CancellationToken Stopping => stopping.Token;

    public bool IsActive => Describe().State is JobState.Waiting or JobState.Working;

    public void Start()
    {
        lock (synchronization) state = JobState.Working;
    }

    public void Add(string text, bool isProblem)
    {
        lock (synchronization)
        {
            lines.Enqueue(new JobLine(++lastLine, text, isProblem));
            if (lines.Count > MostLines) lines.Dequeue();
        }
    }

    public void End(int exitCode)
    {
        lock (synchronization)
        {
            endedAt = DateTimeOffset.UtcNow;
            state = stopping.IsCancellationRequested ? JobState.Stopped : exitCode switch
            {
                ExitCode.Success => JobState.Succeeded,
                ExitCode.NeedsDecision => JobState.NeedsDecision,
                ExitCode.Stopped => JobState.Stopped,
                _ => JobState.Failed,
            };
        }
    }

    public void Stop() => stopping.Cancel();

    public IReadOnlyList<JobLine> ReadAfter(long number)
    {
        lock (synchronization) return lines.Where(line => line.Number > number).ToList();
    }

    public JobView Describe()
    {
        lock (synchronization) return new JobView(Id, title, request.Place, request.Script, request.Variant, request.Command, request.Inputs?.GetValueOrDefault(StepInput)?.FirstOrDefault(), startedBy, StartedAt, endedAt, state, lastLine);
    }

    public void Dispose() => stopping.Dispose();
}
