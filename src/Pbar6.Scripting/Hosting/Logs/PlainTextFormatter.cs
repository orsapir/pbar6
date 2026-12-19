using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace Pbar6.Scripting.Hosting.Logs;

public sealed class PlainTextFormatter : ITextFormatter
{
    private const string WarningMark = "warning: ";

    private static readonly MessageTemplateTextFormatter Text = new("{Message:lj}{NewLine}{Exception}");

    public void Format(LogEvent logEvent, TextWriter output)
    {
        if (logEvent.Level == LogEventLevel.Warning) output.Write(WarningMark);
        Text.Format(logEvent, output);
    }
}
