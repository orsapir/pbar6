namespace Pbar6.Core.Storage.WorkStorage;

public interface IWorkerRegistry
{
    Task<IReadOnlySet<long>> RenewLeases(long runId, string worker, IReadOnlyCollection<long> heldChunks, TimeSpan lease, CancellationToken cancellation);

    Task Leave(long runId, string worker, CancellationToken cancellation);

    Task<int> CountSeenWithin(long runId, TimeSpan period, CancellationToken cancellation);

    Task<int> CountSharingSpeed(long runId, TimeSpan period, CancellationToken cancellation);
}
