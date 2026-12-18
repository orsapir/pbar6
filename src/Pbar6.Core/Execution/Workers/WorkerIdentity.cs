namespace Pbar6.Core.Execution.Workers;

public sealed record WorkerIdentity(string Name)
{
    private const int SuffixLength = 6;

    public static WorkerIdentity CreateForThisProcess() => new($"{Environment.MachineName}-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..SuffixLength]}");
}
