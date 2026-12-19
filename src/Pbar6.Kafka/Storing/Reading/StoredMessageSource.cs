using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Sql.Access;

namespace Pbar6.Kafka.Storing.Reading;

public sealed class StoredMessageSource(SqlDatabase database, string tableName, TimeWindow? window = null) : IDatedSource
{
    private readonly string table = MessageTable.EnsureValid(tableName);
    private readonly TimeWindow dates = window ?? TimeWindow.Everything;

    public IDatedSource UseDateField(string field) => throw new UserDecisionNeededException("The date of a stored message is the time when it was sent. Remove .DateField from the script.");

    public IDatedSource During(TimeWindow wanted) => new StoredMessageSource(database, tableName, wanted);

    public Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation) => database.QuerySnapshot(async session =>
    {
        var recordCount = await session.ReadNumber($"select count(*) from ({SelectIds(scope)}) ids", Arguments(scope));
        var numbered = $"select RECORD_ID, row_number() over (order by RECORD_ID) as record_number from ({SelectIds(scope)}) ids";
        var borders = await session.Read($"select RECORD_ID from ({numbered}) numbered where {session.Dialect.Remainder("record_number", recordsPerRange)} = 0 and record_number < {recordCount} order by record_number", row => row.Text(0), Arguments(scope));
        string?[] edges = [scope.AfterId, .. borders, scope.UpToId];
        return new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), recordCount);
    }, cancellation);

    public async Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation)
    {
        while (true)
        {
            var page = range;
            var ids = await database.Query(session => session.Read(session.Dialect.LimitRows($"{SelectIds(page)} order by RECORD_ID", limit.Records), row => row.Text(0), Arguments(page)), cancellation);
            if (ids.Count == 0) return [];
            var recordById = (await ReadByIds(ids, cancellation)).ToDictionary(record => record.Id);
            if (recordById.Count > 0) return ids.Where(recordById.ContainsKey).Select(id => recordById[id]).ToList();
            range = range with { AfterId = ids[^1] };
        }
    }

    public async Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation)
    {
        var newestOfEachPartition = await database.Query(async session =>
        {
            var messages = new List<StoredMessage>();
            foreach (var part in SqlIdList.Split(ids))
                messages.AddRange(await session.Read($"select PARTITION_NO, OFFSET_NO, SENT_AT, RECORD_ID, MESSAGE_KEY, BODY from {table} message where RECORD_ID in ({SqlIdList.Placeholders(part)}) and not exists (select 1 from {table} newer where newer.RECORD_ID = message.RECORD_ID and newer.PARTITION_NO = message.PARTITION_NO and newer.OFFSET_NO > message.OFFSET_NO)", ReadMessage, [.. SqlIdList.Arguments(part)]));
            return messages;
        }, cancellation);
        return newestOfEachPartition.GroupBy(message => message.RecordId).Select(group => group.MaxBy(message => (message.SentAt, message.Partition))!).Where(message => message.Body is not null).Select(ToRecord).ToList();
    }

    public async Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) => NextRecord.At((await ReadNext(range, new BatchLimit(1, long.MaxValue), cancellation)).FirstOrDefault()?.Id);

    private string SelectIds(KeyRange range) =>
        $"select RECORD_ID from {table} where RECORD_ID is not null{(range.AfterId is null ? "" : " and RECORD_ID > :after_id")}{(range.UpToId is null ? "" : " and RECORD_ID <= :up_to_id")} group by RECORD_ID{NewestMessageIsInDates()}";

    private string NewestMessageIsInDates()
    {
        string[] limits = [.. dates.From is null ? [] : (string[])["max(SENT_AT) >= :sent_from"], .. dates.Until is null ? [] : (string[])["max(SENT_AT) < :sent_until"]];
        return limits.Length == 0 ? "" : $" having {string.Join(" and ", limits)}";
    }

    private SourceRecord ToRecord(StoredMessage message)
    {
        var place = $"{message.Partition}:{message.Offset}";
        try
        {
            return new SourceRecord(message.RecordId!, (JsonObject)JsonNode.Parse(message.Body!)!, place);
        }
        catch (Exception problem) when (problem is JsonException or InvalidCastException)
        {
            throw new UserDecisionNeededException($"Message {place} in {table} is not a JSON object.");
        }
    }

    private static StoredMessage ReadMessage(SqlRow row) => new((int)row.Number(0), row.Number(1), row.Number(2), row.Text(3), row.TextOrNull(4), row.TextOrNull(5));

    private SqlArgument[] Arguments(KeyRange range)
    {
        var arguments = new List<SqlArgument>();
        if (range.AfterId is not null) arguments.Add(("after_id", range.AfterId));
        if (range.UpToId is not null) arguments.Add(("up_to_id", range.UpToId));
        if (dates.From is { } from) arguments.Add(("sent_from", from.ToUnixTimeMilliseconds()));
        if (dates.Until is { } until) arguments.Add(("sent_until", until.ToUnixTimeMilliseconds()));
        return [.. arguments];
    }
}
