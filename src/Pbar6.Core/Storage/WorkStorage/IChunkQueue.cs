using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Storage.WorkStorage;

public interface IChunkQueue
{
    Task<IReadOnlyList<Chunk>> Claim(RunInfo run, string worker, int count, TimeSpan lease, CancellationToken cancellation);

    Task<int> ReadStarts(Chunk chunk, CancellationToken cancellation);

    Task CountStart(Chunk chunk, CancellationToken cancellation);

    Task<bool> SaveProgress(Chunk chunk, StepProgress progress, int attempts, CancellationToken cancellation);

    Task Complete(Chunk chunk, string worker, CancellationToken cancellation);
}
