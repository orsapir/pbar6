using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data.Topics;

public sealed record ConsumerSettings
{
    [Description("Runs get slower when this group has more unread messages than this")]
    public long? SlowDownAbove { get; init; }

    [Description("Runs pause when this group has more unread messages than this")]
    public long? StopAbove { get; init; }
}
