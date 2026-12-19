using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Hosting.Logs;
using Pbar6.Tests.Running;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Formatting;
using Serilog.Parsing;

namespace Pbar6.Tests.Suites.Project;

public static class LogTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a log line for people is only the message", PeopleReadMessages),
        new("a log line for a log system is one JSON object with every detail", LogSystemsReadJson),
        new("a log line of a worker says which run and which worker", WorkersAreNamed),
    ];

    private static Task PeopleReadMessages()
    {
        Expect.Equal("Run \"nightly\" read 12,000 of Übergröße", Write(new PlainTextFormatter(), LogEventLevel.Information), "normal line");
        Expect.Equal("warning: Run \"nightly\" read 12,000 of Übergröße", Write(new PlainTextFormatter(), LogEventLevel.Warning), "warning");
        return Task.CompletedTask;
    }

    private static Task LogSystemsReadJson()
    {
        var line = Write(new JsonLineFormatter(), LogEventLevel.Error, new InvalidOperationException("broken\nhere"));
        Expect.That(!line.Contains('\n'), "one line");
        var json = (JsonObject)JsonNode.Parse(line)!;
        Expect.Equal("2026-12-19T08:00:00.000Z", json["time"]!.GetValue<string>(), "time in UTC");
        Expect.Equal("Error", json["level"]!.GetValue<string>(), "level");
        Expect.Equal("Run \"nightly\" read 12,000 of Übergröße", json["message"]!.GetValue<string>(), "message");
        Expect.Equal(12_000, json["Records"]!.GetValue<int>(), "number as a number");
        Expect.That(json["exception"]!.GetValue<string>().Contains("broken"), "the exception");
        return Task.CompletedTask;
    }

    private static Task WorkersAreNamed()
    {
        var sink = new RememberingSink();
        using var serilog = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var loggers = new SerilogLoggerFactory(serilog);
        var logger = loggers.CreateLogger("worker");
        using (logger.BeginScope(new Dictionary<string, object> { ["Run"] = "nightly", ["Worker"] = "pod-1" })) logger.LogWarning("Chunk {Chunk} was lost", 7);
        var json = (JsonObject)JsonNode.Parse(sink.Line)!;
        Expect.Equal("nightly, pod-1, 7", $"{json["Run"]}, {json["Worker"]}, {json["Chunk"]}", "details");
        return Task.CompletedTask;
    }

    private static string Write(ITextFormatter formatter, LogEventLevel level, Exception? exception = null)
    {
        var output = new StringWriter();
        formatter.Format(new LogEvent(new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.FromHours(2)), level, exception, new MessageTemplateParser().Parse("Run {Run} read {Records:N0} of {Table}"),
            [new("Run", new ScalarValue("\"nightly\"")), new("Records", new ScalarValue(12_000)), new("Table", new ScalarValue("Übergröße"))]), output);
        return output.ToString().TrimEnd();
    }

    private sealed class RememberingSink : ILogEventSink
    {
        public string Line { get; private set; } = "";

        public void Emit(LogEvent logEvent)
        {
            var output = new StringWriter();
            new JsonLineFormatter().Format(logEvent, output);
            Line = output.ToString();
        }
    }
}
