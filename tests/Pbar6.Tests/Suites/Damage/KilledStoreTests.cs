using System.Diagnostics;
using System.Runtime.InteropServices;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.TestData.Orders;
using Pbar6.TestData.Topics;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Topics;

namespace Pbar6.Tests.Suites.Damage;

public static class KilledStoreTests
{
    private const int EventCount = 40_000;
    private const int Kills = 3;
    private const string Topic = "killed.events";
    private const string Table = "EVENTS_LOG";

    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new($"a message store that is killed {Kills} times in the middle stores {EventCount:N0} messages once", KilledStoreLosesNothing),
    ];

    private static async Task KilledStoreLosesNothing()
    {
        var folder = Directory.CreateTempSubdirectory("pbar6-store-").FullName;
        try
        {
            using var broker = new SmallBroker();
            await OrderEvents.Send(broker.Address, Topic, MadeUpData.CreateOrders(EventCount, 5));
            var log = new MessageLog(SqliteConnector.Connect(Path.Combine(folder, "events.db")), Table);
            await MessageTable.ForStore(SqliteConnector.Connect(Path.Combine(folder, "events.db")), Table).Create(CancellationToken.None);
            var settings = WriteSettings(folder, broker.Address);
            for (var kill = 1; kill <= Kills; kill++) await KillInTheMiddle(settings, log, EventCount * kill / (Kills + 1) / 2);
            using var last = StartStore(settings, "--once");
            await last.WaitForExitAsync();

            var inTopic = (await TopicContent.ReadAll(broker.Address, Topic)).Select(message => $"{message.Partition}:{message.Offset} {message.Text}").ToHashSet();
            var inTable = await SqliteConnector.Connect(Path.Combine(folder, "events.db")).Query(session => session.Read($"select PARTITION_NO, OFFSET_NO, BODY from {Table}", row => $"{row.Number(0)}:{row.Number(1)} {row.Text(2)}"), CancellationToken.None);
            Expect.Equal(EventCount, inTable.Count, "stored messages");
            Expect.That(inTopic.SetEquals(inTable), "the table to equal the topic");
        }
        finally
        {
            SqliteHandlePool.CloseIdle(folder);
            Directory.Delete(folder, true);
        }
    }

    private static async Task KillInTheMiddle(string settings, MessageLog log, long enough)
    {
        using var store = StartStore(settings);
        var started = Stopwatch.StartNew();
        while (await log.Count(CancellationToken.None) < enough)
        {
            if (store.HasExited || started.Elapsed > TimeLimit) throw new TestFailedException("the store did not copy messages");
            await Task.Delay(2);
        }
        store.Kill();
        await store.WaitForExitAsync();
        var stored = await log.Count(CancellationToken.None);
        Expect.That(stored < EventCount, $"a kill in the middle, but all {stored} messages were stored");
    }

    private static Process StartStore(string settings, params string[] options)
    {
        var dotnet = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        var start = new ProcessStartInfo(dotnet, [Path.Combine(AppContext.BaseDirectory, "orders-events-store.dll"), "capture", .. options]);
        start.Environment["PBAR6_CONFIG"] = settings;
        return Process.Start(start)!;
    }

    private static string WriteSettings(string folder, string address)
    {
        var settings = new
        {
            IsProduction = false,
            TaskStorage = "orders-db",
            DataSources = new Dictionary<string, object>
            {
                ["orders-db"] = new { Type = "sqlite", Connection = Path.Combine(folder, "events.db") },
                ["kafka"] = new { Type = "kafka", Connection = address, Options = new Dictionary<string, string> { ["session.timeout.ms"] = "6000" } },
            },
            Topics = new Dictionary<string, object> { ["order-events"] = new { DataSource = "kafka", Topic, Store = new { DataSource = "orders-db", Table } } },
            Logging = new { Level = "Warning" },
        };
        var path = Path.Combine(folder, "pbar6.json");
        File.WriteAllText(path, JsonSerializer.Serialize(settings, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        return path;
    }
}
