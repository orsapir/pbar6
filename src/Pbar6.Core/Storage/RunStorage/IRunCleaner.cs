namespace Pbar6.Core.Storage.RunStorage;

public interface IRunCleaner
{
    Task<long> ForgetOldValues(long runId, CancellationToken cancellation);

    Task<long> DeleteTemporaryValues(long runId, CancellationToken cancellation);
}
