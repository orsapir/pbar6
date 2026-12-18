using Pbar6.Core.Histories;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Storage.WorkStorage;

public interface IHistoryRepository
{
    Task<IReadOnlyList<RecordHistory>> ReadByIds(long runId, IReadOnlyCollection<string> ids, CancellationToken cancellation);

    Task<IReadOnlyList<RecordHistory>> ReadPage(long runId, HistoryPosition? after, bool onlyAddedRecords, int count, CancellationToken cancellation);

    Task Save(Chunk chunk, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation);
}
