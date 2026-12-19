using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Databases.Messages;

public sealed class SendOnlyTarget : ISendOnlyTarget, IInspectableFields
{
    private readonly IMessageTopic topic;
    private readonly (long RunId, ISentMessages Messages)? memory;

    public SendOnlyTarget(IMessageTopic topic) => this.topic = topic;

    private SendOnlyTarget(IMessageTopic topic, long runId, ISentMessages messages) : this(topic) => memory = (runId, messages);

    public string Name => topic.Name;

    public ITargetValueFormat ValueFormat => topic.ValueFormat;

    public Task EnsureUsable(CancellationToken cancellation) => topic.EnsureUsable(cancellation);

    public ISendOnlyTarget RememberMessagesOf(long runId, ISentMessages messages) => new SendOnlyTarget(topic, runId, messages);

    public Task<IReadOnlyList<JsonObject>> ReadExamples(CancellationToken cancellation) => topic.ReadExamples(cancellation);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) => topic.InspectFields(usage, fields, cancellation);

    public async Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) => memory is not { } sent || ids.Count == 0
        ? new Dictionary<string, StoredRecord>()
        : (await sent.Messages.Find(sent.RunId, Name, ids, cancellation)).ToDictionary(message => message.Id, message => new StoredRecord(message.Id, message.Body, message.Place));

    public async Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation)
    {
        var sent = memory ?? throw new InvalidOperationException($"Messages to {Name} can only be sent by a run.");
        var replies = await topic.Send(changes.Select(change => new OutgoingMessage(change.Id, CreateWholeBody(change))).ToList(), cancellation);
        var arrived = replies.Where(reply => reply.Outcome == WriteOutcome.Written).Select(reply => new SentMessage(reply.Message.Id, reply.Message.Body, reply.Place)).ToList();
        if (arrived.Count > 0) await sent.Messages.Save(sent.RunId, Name, arrived, cancellation);
        return replies.Select(reply => new WriteReply(reply.Message.Id, reply.Outcome, reply.Reason)).ToList();
    }

    private static JsonObject CreateWholeBody(RecordChange change)
    {
        if (change.Seen is null) return change.NewValues;
        var body = (JsonObject)change.Seen.Fields.DeepClone();
        foreach (var field in change.FieldsToDrop) body.Remove(field);
        foreach (var (field, value) in change.NewValues) body[field] = value?.DeepClone();
        return body;
    }
}
