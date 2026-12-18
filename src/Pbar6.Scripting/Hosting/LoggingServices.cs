using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Hosting;

public static class LoggingServices
{
    private const string FrameworkCategory = "Microsoft";

    public static ILoggingBuilder AddPbar6Logging(this ILoggingBuilder logging, LoggingSettings settings)
    {
        logging.SetMinimumLevel(Enum.Parse<LogLevel>(settings.Level, ignoreCase: true));
        logging.AddFilter(FrameworkCategory, LogLevel.Warning);
        logging.AddConsole(options =>
        {
            options.FormatterName = settings.Format == LoggingSettings.JsonFormat ? ConsoleFormatterNames.Json : PlainFormatter.FormatterName;
            options.LogToStandardErrorThreshold = LogLevel.Warning;
        });
        logging.AddConsoleFormatter<PlainFormatter, ConsoleFormatterOptions>();
        logging.Services.Configure<JsonConsoleFormatterOptions>(options => (options.IncludeScopes, options.UseUtcTimestamp, options.TimestampFormat) = (true, true, "yyyy-MM-ddTHH:mm:ss.fffZ"));
        return logging;
    }
}
