using Pbar6.Core.Runs;

namespace Pbar6.Core.Storage.RunStorage;

public interface IRunReports
{
    Task<RunReport> Create(long runId, CancellationToken cancellation);
}
