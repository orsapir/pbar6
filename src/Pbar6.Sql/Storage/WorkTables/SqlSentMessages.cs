using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlSentMessages(SqlDatabase database) : ISentMessages
{
    public Task<IReadOnlyList<SentMessage>> Find(long runId, string topic, IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<SentMessage>>(async session =>
    {
        var messages = new List<SentMessage>();
        foreach (var part in SqlIdList.Split(ids))
            messages.AddRange(await session.Read(
                $"select RECORD_ID, BODY, PLACE from PBAR6_SENT where RUN_ID = :run_id and TOPIC = :topic and RECORD_ID in ({SqlIdList.Placeholders(part)})",
                row => new SentMessage(row.Text(0), (JsonObject)JsonNode.Parse(row.Text(1))!, row.Text(2)),
                [("run_id", runId), ("topic", topic), .. SqlIdList.Arguments(part)]));
        return messages;
    }, cancellation);

    public Task Save(long runId, string topic, IReadOnlyList<SentMessage> messages, CancellationToken cancellation) => database.Change(async session =>
    {
        foreach (var part in SqlIdList.Split(messages.Select(message => message.Id)))
            await session.Execute($"delete from PBAR6_SENT where RUN_ID = :run_id and TOPIC = :topic and RECORD_ID in ({SqlIdList.Placeholders(part)})", [("run_id", runId), ("topic", topic), .. SqlIdList.Arguments(part)]);
        await session.ExecuteForEach(
            "insert into PBAR6_SENT (RUN_ID, TOPIC, RECORD_ID, BODY, PLACE) values (:run_id, :topic, :record_id, :body, :place)",
            messages,
            message => [("run_id", runId), ("topic", topic), ("record_id", message.Id), ("body", message.Body.ToJsonString()), ("place", message.Place)]);
    }, cancellation);
}
