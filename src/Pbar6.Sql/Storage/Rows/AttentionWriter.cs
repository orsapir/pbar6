using Pbar6.Core.Runs.Progress;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Sql.Storage.Rows;

public static class AttentionWriter
{
    public static async Task Save(SqlSession session, long runId, StepProgress progress)
    {
        var hasItems = await session.ReadNumber($"select count(*) from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind", ("run_id", runId), ("kind", MemoryKind.Attention)) > 0;
        if (!hasItems && progress.Attention.Count == 0) return;

        var shelf = new MemoryShelf(session, MemoryKind.Attention, runId: runId);
        var touchedIds = progress.SolvedIds.Concat(progress.Attention.Select(item => item.RecordId)).Distinct();
        var known = hasItems ? (await shelf.Find(touchedIds)).ToDictionary(row => row.Item, row => Enum.Parse<AttentionState>(row.State!)) : [];
        var newItems = progress.Attention.Where(item => !(item.KeepsEarlierReason && IsKnownAs(item.RecordId, AttentionState.Open))).ToList();
        var solvedIds = progress.SolvedIds.Where(id => !progress.SolvesOnlyOpenItems || IsKnownAs(id, AttentionState.Open));
        var replacedIds = solvedIds.Concat(newItems.Select(item => item.RecordId)).Distinct();
        await shelf.Delete(replacedIds.Where(id => known.ContainsKey(id) && !IsKnownAs(id, AttentionState.Accepted)));
        await shelf.Add(newItems.Where(item => !IsKnownAs(item.RecordId, AttentionState.Accepted)).Select(item => new MemoryRow(item.RecordId, item.Reason, item.State.ToString())).ToList());

        bool IsKnownAs(string id, AttentionState state) => known.TryGetValue(id, out var found) && found == state;
    }
}
