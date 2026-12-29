using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Hosting;
using Pbar6.Scripting.Variants;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Tables;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Commands.Data;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Schedules;
using Pbar6.Web.Schedules.Storage;

namespace Pbar6.Tests.Suites.Commands;

public static class InitTests
{
    private static readonly string[] MayCreateTables = ["TableSet.cs", "SqlDialect.cs", "OracleDialect.cs", "SqliteDialect.cs"];
    private static readonly string[] MayStartCreating = ["InitCommand.cs", "ServeCommand.cs", "SimulatedWorld.cs"];
    private static readonly string[] MadeUpData = ["Pbar6.TestData", "Pbar6.LaptopServer"];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("pbar6 creates nothing by itself, and says what is missing", NothingIsCreatedByItself),
        new("init shows everything, and creates it only when somebody says so", InitAsksFirst),
        new("init finds a column that a newer pbar6 needs", NewColumnIsFound),
        new("only init may create tables", OnlyInitCreates),
    ];

    private static async Task NothingIsCreatedByItself()
    {
        await using var world = await TestWorld.Create(20);
        foreach (var table in TaskTables.ForRuns(world.OrderDatabase).Tables) await world.ExecuteSql($"drop table {table.Name}");
        Func<Task>[] attempts =
        [
            () => world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None),
            () => new HermeticSchema(world.OrderDatabase).EnsureReady(CancellationToken.None),
            () => new ScheduleStore(world.OrderDatabase).Add("orders", null, new Rhythm(5, null, null, null), null, "Dana", CancellationToken.None),
            () => new MessageLog(world.OrderDatabase, "ORDER_EVENTS").EnsureReady(CancellationToken.None),
        ];
        foreach (var attempt in attempts)
        {
            var problem = await Expect.Throws<UserDecisionNeededException>(attempt);
            Expect.That(problem.Message.Contains("pbar init") && problem.Message.Contains("PBAR6_MEMORY"), $"the missing table and the command, but it says: {problem.Message}");
        }
        var tables = await ReadTables(world.OrderDatabase);
        Expect.That(tables.All(table => !table.StartsWith("PBAR6", StringComparison.OrdinalIgnoreCase) && !table.Equals("ORDER_EVENTS", StringComparison.OrdinalIgnoreCase)), $"no new table, but there is {string.Join(", ", tables)}");
    }

    private static async Task InitAsksFirst()
    {
        await WithSettings(async (provider, database, folder) =>
        {
            var (shown, exitCode) = await Init(provider);
            Expect.Equal(ExitCode.NeedsDecision, exitCode, "exit code when tables are missing");
            Expect.That(shown.Contains("create table PBAR6_TASKS") && shown.Contains("create table ORDER_EVENTS") && shown.Contains("NOTHING WAS CREATED"), $"every statement, but it shows: {shown}");
            Expect.Equal(0, (await ReadTables(database)).Count, "tables after looking");

            var file = Path.Combine(folder, "pbar6.sql");
            await Init(provider, "--sql", file);
            var lines = await File.ReadAllLinesAsync(file);
            Expect.Equal((3, "-- in tasks"), (lines.Count(line => line.StartsWith("create table ", StringComparison.Ordinal)), lines[0]), "statements for the database team, and where they belong");
            Expect.Equal(0, (await ReadTables(database)).Count, "tables after writing the file");

            await Expect.Throws<UserDecisionNeededException>(() => Init(provider, "--create", "--only", "ORDERS"));
            await Init(provider, "--create", "--only", "pbar6_tasks");
            Expect.Equal("PBAR6_TASKS", string.Join(", ", await ReadTables(database)), "only the chosen table");

            Expect.Equal(ExitCode.Success, (await Init(provider, "--create")).ExitCode, "exit code after creating");
            Expect.Equal("ORDER_EVENTS, PBAR6_MEMORY, PBAR6_TASKS", string.Join(", ", await ReadTables(database)), "created tables");
            var (last, lastCode) = await Init(provider);
            Expect.That(lastCode == ExitCode.Success && last.Contains("Everything that pbar6 needs is there"), $"nothing left to do, but it shows: {last}");
        });
    }

    private static async Task NewColumnIsFound()
    {
        await using var world = await TestWorld.Create(20);
        var tables = TaskTables.ForRuns(world.OrderDatabase);
        await world.ExecuteSql("alter table PBAR6_TASKS drop column STARTS");
        Expect.Equal("PBAR6_TASKS.STARTS", string.Join(", ", (await tables.FindMissing(CancellationToken.None)).Select(part => part.Name)), "missing parts");
        await tables.Create(CancellationToken.None);
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()))).State, "a run after the column is back");
    }

    private static Task OnlyInitCreates()
    {
        var sources = Directory.GetFiles(Path.Combine(RepositoryFolder.Find(Environment.CurrentDirectory).Path, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part == "obj" || MadeUpData.Contains(part)) || MayStartCreating.Contains(Path.GetFileName(file)))
            .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file))).ToList();
        var creators = sources.Where(source => source.Text.Contains("CreateTableIfMissing") || source.Text.Contains("create table ", StringComparison.OrdinalIgnoreCase)).Select(source => source.Name).Except(MayCreateTables).ToList();
        var starters = sources.Where(source => source.Text.Contains(".Create(cancellation)") && (source.Text.Contains("TableSet") || source.Text.Contains("TaskTables") || source.Text.Contains("MessageTable"))).Select(source => source.Name).Except(MayStartCreating).ToList();
        Expect.That(creators.Count == 0 && starters.Count == 0, $"tables to be created only by init, but also by {string.Join(", ", creators.Concat(starters))}");
        return Task.CompletedTask;
    }

    private static async Task<(string Shown, int ExitCode)> Init(IServiceProvider provider, params string[] words)
    {
        var output = new RecordedOutput();
        var settings = provider.GetRequiredService<PlatformSettings>();
        var exitCode = await new InitCommand(settings, provider.GetRequiredService<DataSourceCatalog>(), new CommandArguments(["init", .. words]), output).Execute(CancellationToken.None);
        return (string.Join('\n', output.Lines), exitCode);
    }

    private static async Task WithSettings(Func<IServiceProvider, SqlDatabase, string, Task> test)
    {
        var folder = Directory.CreateTempSubdirectory("pbar6-init-").FullName;
        try
        {
            var file = Path.Combine(folder, "tasks.db");
            var settings = JsonSerializer.Deserialize<PlatformSettings>($$"""
                { "taskStorage": "tasks", "dataSources": { "tasks": { "type": "sqlite", "connection": {{JsonSerializer.Serialize(file)}} }, "kafka": { "type": "kafka", "connection": "localhost:9" } },
                  "topics": { "events": { "dataSource": "kafka", "topic": "events", "store": { "dataSource": "tasks", "table": "ORDER_EVENTS" } } } }
                """, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            await using var provider = new ServiceCollection().AddLogging().AddDataSourceTypes().AddSingleton(settings).AddSingleton(SourceNames.AsWritten).AddSingleton<DataSourceCatalog>().BuildServiceProvider();
            await test(provider, SqliteConnector.Connect(file), folder);
        }
        finally
        {
            SqliteHandlePool.CloseIdle(folder);
            Directory.Delete(folder, true);
        }
    }

    private static async Task<IReadOnlyList<string>> ReadTables(SqlDatabase database) => (await database.Query(session => session.Read(session.Dialect.SelectTableNames, row => row.Text(0)), CancellationToken.None)).Order(StringComparer.Ordinal).ToList();
}
