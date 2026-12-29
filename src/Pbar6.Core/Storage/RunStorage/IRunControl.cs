namespace Pbar6.Core.Storage.RunStorage;

public interface IRunControl
{
    Task AskWorkersToStop(long runId, CancellationToken cancellation);

    Task<bool> Continue(long runId, string scriptVersion, CancellationToken cancellation);

    Task ChangeVersion(long runId, string scriptVersion, CancellationToken cancellation);

    Task StartUndo(long runId, string scriptVersion, bool mayDelete, CancellationToken cancellation);

    Task<int> RetryOpenRecords(long runId, bool mayDelete, CancellationToken cancellation);

    Task<int> AcceptOpenRecords(long runId, string acceptedBy, string comment, CancellationToken cancellation);
}
