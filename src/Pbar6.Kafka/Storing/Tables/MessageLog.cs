using System.Data.Common;
using Pbar6.Sql.Access;

namespace Pbar6.Kafka.Storing.Tables;

public sealed class MessageLog(SqlDatabase database, string tableName)
{
    private const int RowsPerDelete = 10_000;

    private readonly string table = MessageTable.EnsureValid(tableName);

    public Task EnsureCreated(CancellationToken cancellation) => database.Change(async session =>
    {
        foreach (var (name, columns) in MessageTable.Describe(table, session.Dialect)) await session.Execute(session.Dialect.CreateTableIfMissing(name, columns));
    }, cancellation);

    public Task<IReadOnlyDictionary<int, long>> ReadPositions(CancellationToken cancellation) => database.Query<IReadOnlyDictionary<int, long>>(async session =>
        (await session.Read("select PARTITION_NO, NEXT_OFFSET from PBAR6_STORE_POSITION where STORE_TABLE = :store_table", row => (Partition: (int)row.Number(0), Next: row.Number(1)), ("store_table", table))).ToDictionary(position => position.Partition, position => position.Next), cancellation);

    public async Task StartPartition(int partition, long offset, CancellationToken cancellation)
    {
        if ((await ReadPositions(cancellation)).ContainsKey(partition)) return;
        try
        {
            await database.Change(session => session.Execute("insert into PBAR6_STORE_POSITION (STORE_TABLE, PARTITION_NO, NEXT_OFFSET) values (:store_table, :partition_no, :next_offset)",
                ("store_table", table), ("partition_no", partition), ("next_offset", offset)), cancellation);
        }
        catch (DbException problem) when (database.Dialect.IsUniqueViolation(problem))
        {
        }
    }

    public Task<bool> Append(int partition, long expectedPosition, IReadOnlyList<StoredMessage> messages, CancellationToken cancellation) => database.Change(async session =>
    {
        if (!await TryMove(session, partition, expectedPosition, messages[^1].Offset + 1)) return false;
        await session.ExecuteForEach(
            $"insert into {table} (PARTITION_NO, OFFSET_NO, SENT_AT, RECORD_ID, MESSAGE_KEY, BODY, CAPTURED_AT) values (:partition_no, :offset_no, :sent_at, :record_id, :message_key, :body, {session.Dialect.CurrentTimeInMilliseconds})",
            messages,
            message => [("partition_no", message.Partition), ("offset_no", message.Offset), ("sent_at", message.SentAt), ("record_id", message.RecordId), ("message_key", message.Key), ("body", message.Body)]);
        return true;
    }, cancellation);

    public Task<bool> RecordGap(int partition, long expectedPosition, long firstLeft, CancellationToken cancellation) => database.Change(async session =>
    {
        if (!await TryMove(session, partition, expectedPosition, firstLeft)) return false;
        await session.Execute($"insert into PBAR6_STORE_GAP (STORE_TABLE, PARTITION_NO, FROM_OFFSET, TO_OFFSET, NOTICED_AT) values (:store_table, :partition_no, :from_offset, :to_offset, {session.Dialect.CurrentTimeInMilliseconds})",
            ("store_table", table), ("partition_no", partition), ("from_offset", expectedPosition), ("to_offset", firstLeft));
        return true;
    }, cancellation);

    public Task<IReadOnlyList<MessageGap>> ReadGaps(CancellationToken cancellation) => database.Query<IReadOnlyList<MessageGap>>(async session =>
        await session.Read("select PARTITION_NO, FROM_OFFSET, TO_OFFSET from PBAR6_STORE_GAP where STORE_TABLE = :store_table order by PARTITION_NO, FROM_OFFSET", row => new MessageGap((int)row.Number(0), row.Number(1), row.Number(2)), ("store_table", table)), cancellation);

    public Task<long> Count(CancellationToken cancellation) => database.Query(session => session.ReadNumber($"select count(*) from {table}"), cancellation);

    public async Task<long> DeleteOlderThan(TimeSpan age, CancellationToken cancellation)
    {
        var total = 0L;
        while (true)
        {
            var deleted = await database.Change(async session =>
            {
                var oldest = session.Dialect.LimitRows($"select CAPTURED_AT from {table} where CAPTURED_AT < {session.Dialect.CurrentTimeInMilliseconds} - :age order by CAPTURED_AT", RowsPerDelete);
                var border = await session.ReadNumber($"select max(CAPTURED_AT) from ({oldest}) oldest", ("age", (long)age.TotalMilliseconds));
                return await session.Execute($"delete from {table} where CAPTURED_AT <= :border", ("border", border));
            }, cancellation);
            if (deleted == 0) return total;
            total += deleted;
        }
    }

    private async Task<bool> TryMove(SqlSession session, int partition, long expectedPosition, long nextPosition) => await session.Execute(
        "update PBAR6_STORE_POSITION set NEXT_OFFSET = :next_offset where STORE_TABLE = :store_table and PARTITION_NO = :partition_no and NEXT_OFFSET = :expected_offset",
        ("next_offset", nextPosition), ("store_table", table), ("partition_no", partition), ("expected_offset", expectedPosition)) == 1;
}
