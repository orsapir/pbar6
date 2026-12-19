using Pbar6.Core.Runs.Progress;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Rows;

public static class AttentionWriter
{
    public static async Task Save(SqlSession session, long runId, StepProgress progress)
    {
        SqlArgument id = ("run_id", runId);
        var hasItems = await session.ReadNumber("select count(*) from PBAR6_ATTENTION where RUN_ID = :run_id", id) > 0;
        var newItems = hasItems ? await SkipItemsWithEarlierReason(session, id, progress.Attention) : progress.Attention;
        if (hasItems) await DeleteReplacedItems(session, id, progress.SolvedIds.Concat(newItems.Select(item => item.RecordId)).Distinct());

        var acceptedIds = hasItems ? await FindIds(session, id, AttentionState.Accepted, newItems.Select(item => item.RecordId)) : [];
        await session.ExecuteForEach(
            "insert into PBAR6_ATTENTION (RUN_ID, RECORD_ID, ITEM_STATE, REASON) values (:run_id, :record_id, :item_state, :reason)",
            newItems.Where(item => !acceptedIds.Contains(item.RecordId)).ToList(),
            item => [id, ("record_id", item.RecordId), ("item_state", item.State.ToString()), ("reason", item.Reason)]);
    }

    private static async Task<IReadOnlyList<AttentionItem>> SkipItemsWithEarlierReason(SqlSession session, SqlArgument runId, IReadOnlyList<AttentionItem> items)
    {
        var openIds = await FindIds(session, runId, AttentionState.Open, items.Where(item => item.KeepsEarlierReason).Select(item => item.RecordId));
        return items.Where(item => !item.KeepsEarlierReason || !openIds.Contains(item.RecordId)).ToList();
    }

    private static async Task DeleteReplacedItems(SqlSession session, SqlArgument runId, IEnumerable<string> ids)
    {
        foreach (var part in SqlIdList.Split(ids))
            await session.Execute($"delete from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE <> :accepted and RECORD_ID in ({SqlIdList.Placeholders(part)})", [runId, ("accepted", nameof(AttentionState.Accepted)), .. SqlIdList.Arguments(part)]);
    }

    private static async Task<HashSet<string>> FindIds(SqlSession session, SqlArgument runId, AttentionState state, IEnumerable<string> ids)
    {
        var found = new HashSet<string>();
        foreach (var part in SqlIdList.Split(ids))
            found.UnionWith(await session.Read($"select RECORD_ID from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE = :item_state and RECORD_ID in ({SqlIdList.Placeholders(part)})", row => row.Text(0), [runId, ("item_state", state.ToString()), .. SqlIdList.Arguments(part)]));
        return found;
    }
}
