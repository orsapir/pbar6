using System.Data.Common;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Kafka.Storing.Tables;

public sealed class MessageLog(SqlDatabase database, string tableName)
{
    private const int RowsPerDelete = 10_000;
    private const string Position = "kafka-position";
    private const string Gap = "kafka-gap";

    private readonly string table = MessageTable.EnsureValid(tableName);

    public Task EnsureCreated(CancellationToken cancellation) => database.Change(async session =>
    {
        await session.Execute(session.Dialect.CreateTableIfMissing(table, MessageTable.Describe(session.Dialect)));
        await MemoryTable.CreateIfMissing(session);
    }, cancellation);

    public Task<IReadOnlyDictionary<int, long>> ReadPositions(CancellationToken cancellation) => database.Query<IReadOnlyDictionary<int, long>>(async session =>
        (await new MemoryShelf(session, Position, table).ReadAll()).ToDictionary(row => int.Parse(row.Item), row => row.NumberValue!.Value), cancellation);

    public async Task StartPartition(int partition, long offset, CancellationToken cancellation)
    {
        if ((await ReadPositions(cancellation)).ContainsKey(partition)) return;
        try
        {
            await database.Change(session => new MemoryShelf(session, Position, table).Add([new MemoryRow(partition.ToString(), NumberValue: offset)]), cancellation);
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
        await new MemoryShelf(session, Gap, table).Add([new MemoryRow($"{partition}:{expectedPosition}", JsonSerializer.Serialize(new MessageGap(partition, expectedPosition, firstLeft)))]);
        return true;
    }, cancellation);

    public Task<IReadOnlyList<MessageGap>> ReadGaps(CancellationToken cancellation) => database.Query<IReadOnlyList<MessageGap>>(async session =>
        (await new MemoryShelf(session, Gap, table).ReadAll()).Select(row => JsonSerializer.Deserialize<MessageGap>(row.Body!)!).OrderBy(gap => (gap.Partition, gap.From)).ToList(), cancellation);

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

    private Task<bool> TryMove(SqlSession session, int partition, long expectedPosition, long nextPosition) => new MemoryShelf(session, Position, table).TryMove(partition.ToString(), expectedPosition, nextPosition);
}
