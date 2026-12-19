using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlSentMessages(SqlDatabase database) : ISentMessages
{
    public Task<IReadOnlyList<SentMessage>> Find(long runId, string topic, IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<SentMessage>>(async session =>
        (await new MemoryShelf(session, MemoryKind.Sent, topic, runId).Find(ids)).Select(row => new SentMessage(row.Item, (JsonObject)JsonNode.Parse(row.Body!)!, row.Remark!)).ToList(), cancellation);

    public Task Save(long runId, string topic, IReadOnlyList<SentMessage> messages, CancellationToken cancellation) => database.Change(session =>
        new MemoryShelf(session, MemoryKind.Sent, topic, runId).Replace(messages.Select(message => new MemoryRow(message.Id, message.Body.ToJsonString(), Remark: message.Place)).ToList()), cancellation);
}
