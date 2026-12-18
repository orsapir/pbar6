using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Rows;

public static class ChunkInserter
{
    public static async Task InsertRanges(SqlSession session, long runId, RunPhase phase, IReadOnlyList<KeyRange> ranges)
    {
        var lastNumber = await ReadLastNumber(session, runId);
        await session.ExecuteForEach(
            "insert into PBAR6_CHUNK (RUN_ID, CHUNK_NO, PHASE, AFTER_ID, UP_TO_ID) values (:run_id, :chunk_no, :phase, :after_id, :up_to_id)",
            ranges.Select((range, index) => (range, Number: lastNumber + index + 1)).ToList(),
            entry => [("run_id", runId), ("chunk_no", entry.Number), ("phase", (int)phase), ("after_id", entry.range.AfterId), ("up_to_id", entry.range.UpToId)]);
    }

    public static async Task InsertIdLists(SqlSession session, long runId, IReadOnlyList<string[]> idLists)
    {
        var lastNumber = await ReadLastNumber(session, runId);
        await session.ExecuteForEach(
            "insert into PBAR6_CHUNK (RUN_ID, CHUNK_NO, PHASE, ONLY_IDS) values (:run_id, :chunk_no, :phase, :only_ids)",
            idLists.Select((ids, index) => (ids, Number: lastNumber + index + 1)).ToList(),
            entry => [("run_id", runId), ("chunk_no", entry.Number), ("phase", (int)RunPhase.Work), ("only_ids", JsonSerializer.Serialize(entry.ids))]);
    }

    private static async Task<long> ReadLastNumber(SqlSession session, long runId) => Math.Max(
        await session.ReadNumber("select max(CHUNK_NO) from PBAR6_CHUNK where RUN_ID = :run_id", ("run_id", runId)),
        await session.ReadNumber("select max(CHUNK_NO) from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id", ("run_id", runId)));
}
