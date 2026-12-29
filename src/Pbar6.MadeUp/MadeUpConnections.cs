using Pbar6.Scripting.References;

namespace Pbar6.MadeUp;

public static class MadeUpConnections
{
    public static ISourceReference<Minute> EveryMinute() => new MinuteReference();

    public static ITargetReference Notes() => new NotesReference();
}
