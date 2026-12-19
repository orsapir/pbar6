using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Targets;

namespace Pbar6.Core.Databases.Messages;

public interface IMessageTopic : IFormatExamples, IInspectableFields
{
    string Name { get; }

    ITargetValueFormat ValueFormat { get; }

    Task EnsureUsable(CancellationToken cancellation);

    Task<IReadOnlyList<SendReply>> Send(IReadOnlyList<OutgoingMessage> messages, CancellationToken cancellation);
}
