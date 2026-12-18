using Pbar6.Core.Runs.Progress;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Rows;

public static class AttentionWriter
{
    public static async Task Save(SqlSession session, long runId, StepProgress progress)
    {
        SqlArgument id = ("run_id", runId);
        SqlArgument accepted = ("accepted", nameof(AttentionState.Accepted));
        var hasItems = await session.ReadNumber("select count(*) from PBAR6_ATTENTION where RUN_ID = :run_id", id) > 0;
        var replacedIds = progress.SolvedIds.Concat(progress.Attention.Select(item => item.RecordId)).Distinct();
        if (hasItems)
            foreach (var part in SqlIdList.Split(replacedIds))
                await session.Execute($"delete from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE <> :accepted and RECORD_ID in ({SqlIdList.Placeholders(part)})", [id, accepted, .. SqlIdList.Arguments(part)]);

        var acceptedIds = hasItems ? await ReadAcceptedIds(session, id, accepted) : [];
        await session.ExecuteForEach(
            "insert into PBAR6_ATTENTION (RUN_ID, RECORD_ID, ITEM_STATE, REASON) values (:run_id, :record_id, :item_state, :reason)",
            progress.Attention.Where(item => !acceptedIds.Contains(item.RecordId)).ToList(),
            item => [id, ("record_id", item.RecordId), ("item_state", item.State.ToString()), ("reason", item.Reason)]);
    }

    private static async Task<HashSet<string>> ReadAcceptedIds(SqlSession session, SqlArgument runId, SqlArgument accepted) =>
        [.. await session.Read("select RECORD_ID from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE = :accepted", row => row.Text(0), runId, accepted)];
}
