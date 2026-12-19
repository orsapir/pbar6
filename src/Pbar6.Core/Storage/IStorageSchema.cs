namespace Pbar6.Core.Storage;

public interface IStorageSchema
{
    Task EnsureReady(CancellationToken cancellation);
}
