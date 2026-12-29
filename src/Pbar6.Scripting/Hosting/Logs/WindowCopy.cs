using Serilog.Core;
using Serilog.Events;

namespace Pbar6.Scripting.Hosting.Logs;

public sealed class WindowCopy(string file) : ILogEventSink
{
    private static readonly PlainTextFormatter Text = new();

    private readonly Lock synchronization = new();

    public void Emit(LogEvent logEvent)
    {
        lock (synchronization)
        {
            using var writer = new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite));
            Text.Format(logEvent, writer);
        }
    }
}
