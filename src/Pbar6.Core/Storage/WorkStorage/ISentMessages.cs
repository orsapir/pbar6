namespace Pbar6.Core.Storage.WorkStorage;

public interface ISentMessages
{
    Task<IReadOnlyList<SentMessage>> Find(long runId, string topic, IReadOnlyCollection<string> ids, CancellationToken cancellation);

    Task Save(long runId, string topic, IReadOnlyList<SentMessage> messages, CancellationToken cancellation);
}
