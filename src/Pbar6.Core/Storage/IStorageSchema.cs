namespace Pbar6.Core.Storage;

public interface IStorageSchema
{
    Task EnsureCreated(CancellationToken cancellation);
}
