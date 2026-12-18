using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Planning;

public sealed class TargetSnapshot(IReadOnlyDictionary<string, IReadOnlyDictionary<string, StoredRecord>> recordsByTarget, IEnumerable<RecordHistory> histories)
{
    private readonly Dictionary<HistoryPosition, RecordHistory> historyByPosition = histories.ToDictionary(history => history.Position);

    public StoredRecord? FindRecord(string target, string id) => recordsByTarget[target].GetValueOrDefault(id);

    public RecordHistory? FindHistory(string target, string id) => historyByPosition.GetValueOrDefault(new HistoryPosition(target, id));
}
