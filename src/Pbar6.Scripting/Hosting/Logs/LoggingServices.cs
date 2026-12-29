using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Serilog;
using Serilog.Events;
using Serilog.Formatting;

namespace Pbar6.Scripting.Hosting.Logs;

public static class LoggingServices
{
    private const string FrameworkCategory = "Microsoft";

    public static ILoggingBuilder AddPbar6Logging(this ILoggingBuilder logging, LoggingSettings settings)
    {
        ITextFormatter formatter = settings.Format == LoggingSettings.JsonFormat ? new JsonLineFormatter() : new PlainTextFormatter();
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Is(Enum.Parse<LogEventLevel>(settings.Level, ignoreCase: true))
            .MinimumLevel.Override(FrameworkCategory, LogEventLevel.Warning)
            .WriteTo.Console(formatter, standardErrorFromLevel: LogEventLevel.Warning);
        if (Environment.GetEnvironmentVariable(PersonWindow.Variable) is { Length: > 0 } file) configuration.WriteTo.Sink(new WindowCopy(file));
        logging.SetMinimumLevel(LogLevel.Trace);
        return logging.AddSerilog(configuration.CreateLogger(), dispose: true);
    }
}
