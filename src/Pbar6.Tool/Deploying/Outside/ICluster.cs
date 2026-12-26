namespace Pbar6.Tool.Deploying.Outside;

public interface ICluster
{
    Task EnsureMayStart(CancellationToken cancellation);

    Task<IReadOnlyList<string>> FindMissingSecrets(IReadOnlyList<string> names, CancellationToken cancellation);

    Task Create(IReadOnlyList<JsonObject> resources, CancellationToken cancellation);

    Task<IReadOnlyList<PodState>> ReadPods(string job, CancellationToken cancellation);

    Task<string> ReadLog(string pod, int lines, CancellationToken cancellation);

    Task<string> FindTrouble(string job, CancellationToken cancellation);

    Task Remove(string job, CancellationToken cancellation);
}
