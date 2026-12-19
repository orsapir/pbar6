using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Laptop.Simulation.Memory;

public sealed class MemoryTopic(string name, MemoryRecords newestMessages, ITargetValueFormat valueFormat, IReadOnlyList<JsonObject> examples) : IMessageTopic
{
    public string Name => name;

    public ITargetValueFormat ValueFormat => valueFormat;

    public Task EnsureUsable(CancellationToken cancellation) => Task.CompletedTask;

    public Task<IReadOnlyList<JsonObject>> ReadExamples(CancellationToken cancellation) => Task.FromResult(examples);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<FieldConcern>>([]);

    public Task<IReadOnlyList<SendReply>> Send(IReadOnlyList<OutgoingMessage> messages, CancellationToken cancellation)
    {
        foreach (var message in messages) newestMessages.Put(message.Id, message.Body);
        return Task.FromResult<IReadOnlyList<SendReply>>(messages.Select(message => new SendReply(message, WriteOutcome.Written, "memory")).ToList());
    }
}
