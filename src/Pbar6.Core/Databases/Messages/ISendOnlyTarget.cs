using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Databases.Messages;

public interface ISendOnlyTarget : IRecordTarget, IFormatExamples
{
    Task EnsureUsable(CancellationToken cancellation);

    ISendOnlyTarget RememberMessagesOf(long runId, ISentMessages memory);
}
