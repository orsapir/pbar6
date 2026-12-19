using Pbar6.Core.Problems;
using Pbar6.Core.Runs.Progress;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Rows;

public static class ChunkFence
{
    public const string Condition = $"RUN_ID = :run_id and {TaskTable.IsOpen} and TASK_NO = :chunk_no and LEASE_NO = :lease_no";

    public static SqlArgument[] Arguments(Chunk chunk) => [("run_id", chunk.RunId), ("chunk_no", chunk.Number), ("lease_no", chunk.LeaseNumber)];

    public static async Task UpdateOwnChunk(SqlSession session, Chunk chunk, string assignments, params SqlArgument[] arguments)
    {
        var affectedRows = await session.Execute($"update {TaskTable.Name} set {assignments} where {Condition}", [.. arguments, .. Arguments(chunk)]);
        if (affectedRows != 1) throw new ChunkLostException(chunk.Number);
    }
}
