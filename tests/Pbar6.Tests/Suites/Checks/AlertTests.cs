using Microsoft.Extensions.Logging;
using Pbar6.Hermetic.Alerting;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Storage;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Checks;

public static class AlertTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a difference warns when it is new or has doubled, and not again and again", WarnsOnce),
        new("a comparison that failed is an error in the log", FailureIsError),
    ];

    private static async Task WarnsOnce()
    {
        await using var world = await TestWorld.Create(20);
        async Task<string> Report(params long[] records)
        {
            var logger = new RememberingLogger();
            var groups = records.Select((count, position) => new DifferenceGroup($"group{position}", "index", "amount", "different", count, DateTimeOffset.UnixEpoch, "70", "1", "2", null, null)).Where(group => group.Records > 0).ToList();
            await new DifferenceAlerts(new SqlReportedDifferences(world.OrderDatabase), logger).Report(new CheckSummary("orders", groups.Count, groups), CancellationToken.None);
            return string.Join("; ", logger.Lines.Select(line => $"{line.Level} {line.Change} {line.Group}"));
        }
        Expect.Equal("", await Report(), "nothing to say");
        Expect.Equal("Warning NEW group0", await Report(10), "a new difference");
        Expect.Equal("", await Report(10), "the same difference");
        Expect.Equal("", await Report(19), "a little more");
        Expect.Equal("Warning GROWN group0", await Report(20), "twice as many as reported");
        Expect.Equal("", await Report(20), "still the same");
        Expect.Equal("Warning NEW group1", await Report(20, 5), "another one");
        Expect.Equal("Information GONE group0", await Report(0, 5), "the first one is gone");
        Expect.Equal("Warning NEW group0", await Report(10, 5), "it came back");
    }

    private static Task FailureIsError()
    {
        var logger = new RememberingLogger();
        new DifferenceAlerts(null!, logger).ReportFailure("orders", new TimeoutException("the database is away"));
        Expect.Equal((LogLevel.Error, "NOT CHECKED"), (logger.Lines.Single().Level, logger.Lines.Single().Change), "level and change");
        return Task.CompletedTask;
    }

    private sealed class RememberingLogger : ILogger<DifferenceAlerts>
    {
        public List<(LogLevel Level, string Change, string? Group)> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = ((IEnumerable<KeyValuePair<string, object?>>)state!).ToDictionary(field => field.Key, field => field.Value?.ToString());
            Lines.Add((logLevel, fields["Change"]!, fields.GetValueOrDefault("Group")));
        }
    }
}
