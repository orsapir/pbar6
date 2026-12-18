using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace Pbar6.Scripting.Hosting;

public sealed class PlainFormatter() : ConsoleFormatter(FormatterName)
{
    public const string FormatterName = "pbar6-plain";

    public override void Write<TState>(in LogEntry<TState> entry, IExternalScopeProvider? scopes, TextWriter writer)
    {
        if (entry.LogLevel == LogLevel.Warning) writer.Write("warning: ");
        writer.WriteLine(entry.Formatter(entry.State, entry.Exception));
        if (entry.Exception is not null) writer.WriteLine(entry.Exception);
    }
}
