using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Pbar6.Core.Runs;
using Pbar6.Laptop;
using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Endpoints;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Sql.Storage.Tables;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Damage;

public static class KilledProcessTests
{
    private const int OrderCount = 50_000;
    private const int Processes = 3;
    private const int Kills = 8;
    private const int Port = 9377;
    private const int LinesToShow = 12;

    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(90);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new($"real processes are killed {Kills} times while they work on {OrderCount:N0} orders", KilledProcessesLoseNothing),
    ];

    private static async Task KilledProcessesLoseNothing()
    {
        var folder = Path.Combine(Path.GetTempPath(), "pbar6-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var orderDatabase = SqliteConnector.Connect(Path.Combine(folder, "orders.db"));
            var tables = new OrderTables(orderDatabase, SqliteConnector.Connect(Path.Combine(folder, "crm.db")));
            var orders = MadeUpData.CreateOrders(OrderCount, 5).ToList();
            await tables.CreateAndFill(orders, CancellationToken.None);
            await TaskTables.ForRuns(orderDatabase).Create(CancellationToken.None);
            var documents = new DocumentStore();
            var index = new StandInOrderIndex(documents);
            await index.CreateIndex(index.MainIndex);
            await index.Fill(index.MainIndex, orders);
            using var server = new LocalHttpServer(Port, new StandInApi(documents, new NoFaults()).Answer);
            server.Start();

            var kills = await WorkWhileProcessesAreKilled(folder);
            var storage = TestServices.CreateStorage(orderDatabase);
            var run = await storage.Runs.FindByName("killed", CancellationToken.None);
            Expect.Equal(RunState.Passed, run!.State, "state");
            Expect.Equal(Kills, kills, "killed processes");

            var rows = await tables.ReadAll(CancellationToken.None);
            var stored = await index.ReadAll(index.MainIndex);
            foreach (var order in orders)
            {
                var id = order.OrderId.ToString();
                var expected = order with { Country = MadeUpData.CountryOf(order.CustomerId) };
                Expect.Equal(expected, rows[id], $"row {id}");
                Expect.Equal(expected.Country, stored[id]["country"]?.GetValue<string>(), $"country of document {id}");
            }
        }
        finally
        {
            SqliteHandlePool.CloseIdle(folder);
            Directory.Delete(folder, true);
        }
    }

    private static async Task<int> WorkWhileProcessesAreKilled(string folder)
    {
        var configurationPath = WriteConfiguration(folder);
        var random = new Random(3);
        var output = new ConcurrentQueue<string>();
        var processes = Enumerable.Range(0, Processes).Select(_ => StartWorker(configurationPath, output)).ToList();
        var kills = 0;
        var started = Stopwatch.StartNew();
        while (processes.Any(process => !process.HasExited))
        {
            if (started.Elapsed > TimeLimit) throw DescribeStuckWorkers(processes, output);
            await Task.Delay(random.Next(700, 1_200));
            var victim = processes.FindIndex(process => !process.HasExited);
            if (kills == Kills || victim < 0) continue;
            processes[victim].Kill();
            await processes[victim].WaitForExitAsync();
            processes.RemoveAt(victim);
            processes.Add(StartWorker(configurationPath, output));
            kills++;
        }
        return kills;
    }

    private static InvalidOperationException DescribeStuckWorkers(IReadOnlyList<Process> processes, ConcurrentQueue<string> output)
    {
        foreach (var process in processes.Where(process => !process.HasExited))
        {
            process.Kill();
            process.WaitForExit();
        }
        return new InvalidOperationException($"The workers did not finish in {TimeLimit.TotalSeconds:N0} seconds. Their last words:\n{string.Join('\n', output.TakeLast(LinesToShow))}");
    }

    private static Process StartWorker(string configurationPath, ConcurrentQueue<string> output)
    {
        var script = Path.Combine(AppContext.BaseDirectory, "orders-country.dll");
        var start = new ProcessStartInfo(FindDotnet(), [script, "run", "--name", "killed", "--from", "2000-01-01", "--until", "2100-01-01"]) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["PBAR6_CONFIG"] = configurationPath;
        var process = Process.Start(start)!;
        process.OutputDataReceived += (_, line) => output.Enqueue($"{process.Id}: {line.Data}");
        process.ErrorDataReceived += (_, line) => output.Enqueue($"{process.Id}: {line.Data}");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static string FindDotnet() =>
        Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));

    private static string WriteConfiguration(string folder)
    {
        const string SqliteType = "sqlite";
        var configuration = new
        {
            IsProduction = false,
            TaskStorage = "orders-db",
            DataSources = new Dictionary<string, object>
            {
                ["orders-db"] = new { Type = SqliteType, Connection = Path.Combine(folder, "orders.db") },
                ["crm"] = new { Type = SqliteType, Connection = Path.Combine(folder, "crm.db") },
                ["search"] = new { Type = "elasticsearch", Connection = $"http://localhost:{Port}" },
            },
            Datasets = new Dictionary<string, object> { ["ORDERS"] = new { DataSource = "orders-db", Table = "ORDERS", Index = "orders" } },
            Indices = new Dictionary<string, object> { ["orders"] = new { DataSource = "search", ReadAlias = "read-orders", IdField = "orderId" } },
            Execution = new { ParallelBatches = 3, RecordsPerChunk = 2_000, RecordsPerBatch = 200, LeaseSeconds = 2.0 },
        };
        var path = Path.Combine(folder, "pbar6.json");
        File.WriteAllText(path, JsonSerializer.Serialize(configuration, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        return path;
    }
}
