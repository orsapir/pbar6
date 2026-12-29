using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Hosting.Logs;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;
using Pbar6.Web.Jobs.Running;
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
        new("a program that a worker starts keeps the level and the fields of its log lines", ProgramLinesKeepFields),
        new("people always read text, and only a pod writes JSON", OnlyPodsWriteJson),
        new("a window for the person leaves a copy of everything it said", WindowLeavesCopy),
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

    private static Task ProgramLinesKeepFields()
    {
        var line = ProgramLogLine.Read("""{"time":"2026-12-19T08:00:00.000Z","level":"Warning","message":"DIFFERENCE NEW in orders","Change":"NEW","Records":12}""", false);
        Expect.Equal((LogLevel.Warning, "DIFFERENCE NEW in orders", "NEW", 12L), (line.Level, line.Message, line.Fields["Change"], line.Fields["Records"]), "line of a program");
        foreach (var text in new[] { "only text", "[1, 2]", "{ \"a\": 1 }", "{ broken" })
            Expect.Equal((LogLevel.Warning, text, 0), (ProgramLogLine.Read(text, true).Level, ProgramLogLine.Read(text, true).Message, ProgramLogLine.Read(text, true).Fields.Count), "any other line");
        return Task.CompletedTask;
    }

    private static Task OnlyPodsWriteJson()
    {
        var settings = new LoggingSettings { Format = LoggingSettings.JsonFormat, Level = "Debug" };
        Expect.Equal((LoggingSettings.PlainFormat, "Debug"), (LoggingChoice.Choose(settings, null, isInPod: false).Format, LoggingChoice.Choose(settings, null, isInPod: false).Level), "format and level on a computer");
        Expect.Equal(LoggingSettings.JsonFormat, LoggingChoice.Choose(settings, null, isInPod: true).Format, "format in a pod");
        Expect.Equal(LoggingSettings.PlainFormat, LoggingChoice.Choose(settings, LoggingSettings.PlainFormat, isInPod: true).Format, "format that a program asked for");
        return Task.CompletedTask;
    }

    private static async Task WindowLeavesCopy()
    {
        using var folder = new TemporaryFolder();
        var file = Path.Combine(folder.Path, "window.txt");
        await File.WriteAllTextAsync(file, "");
        using (var serilog = new LoggerConfiguration().WriteTo.Sink(new WindowCopy(file)).CreateLogger())
            await Task.WhenAll(Enumerable.Range(1, 40).Select(number => Task.Run(() => serilog.Information("Line {Number} of Übergröße", number))));
        var lines = await File.ReadAllLinesAsync(file);
        Expect.Equal(40, lines.Distinct().Count(), "different lines");
        Expect.That(lines.All(line => line.StartsWith("Line ", StringComparison.Ordinal) && line.EndsWith(" of Übergröße", StringComparison.Ordinal)), $"whole lines, but there is {string.Join(" | ", lines.Take(3))}");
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
