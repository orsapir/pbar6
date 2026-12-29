using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Explaining;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Scripting.Variants;
using Pbar6.Sql.Access;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Project;

public static class SettingsTests
{
    private const string Laptop = """{ "isProduction": false, "dataSources": { "orders-db": { "type": "sqlite", "connection": "a.db" }, "archive-db": { "type": "sqlite", "connection": "b.db" } }, "execution": { "recordsPerBatch": 500 } }""";
    private const string Shared = """{ "taskStorage": "orders-db", "execution": { "recordsPerBatch": 100, "recordsPerChunk": 7000 } }""";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the settings of a place change only what they name", PlaceChangesOnlyWhatItNames),
        new("a setting with a typing mistake is refused by name", TypingMistakeIsRefused),
        new("settings that do not fit together are refused", ContradictionIsRefused),
        new("a place that does not say if it is production is refused", ProductionIsNeverGuessed),
        new("production needs a highest speed", ProductionNeedsSpeed),
        new("a place that is not production can't change the data of production", PlacesStayApart),
        new("a missing file with a login is named in plain words", MissingLoginIsNamed),
        new("every setting is explained, also for editors", EverySettingIsExplained),
        new("every data source type of the project is found without a list", TypesAreFound),
        new("a variant uses other data sources and has its own runs", VariantReplacesSources),
        new("a replacement that the script does not use is refused", UnusedReplacementIsRefused),
    ];

    private static Task PlaceChangesOnlyWhatItNames()
    {
        using var folder = new SettingsFolder(Shared, Laptop);
        var execution = folder.Load().Settings.Execution.ToExecutionSettings();
        Expect.Equal((500, 7_000), (execution.RecordsPerBatch, execution.RecordsPerChunk), "records per batch and chunk");
        return Task.CompletedTask;
    }

    private static async Task TypingMistakeIsRefused()
    {
        using var folder = new SettingsFolder(Shared.Replace("recordsPerChunk", "recordPerChunk"), Laptop);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(folder.Load));
        Expect.That(problem.Message.Contains("recordPerChunk"), $"the wrong name in the message, but it is: {problem.Message}");
    }

    private static async Task ContradictionIsRefused()
    {
        using var folder = new SettingsFolder(Shared.Replace("\"taskStorage\": \"orders-db\"", "\"taskStorage\": \"nowhere\""), Laptop);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(folder.Load));
        Expect.That(problem.Message.Contains("nowhere"), $"the missing name in the message, but it is: {problem.Message}");
    }

    private static async Task ProductionIsNeverGuessed()
    {
        foreach (var shared in new[] { Shared, Shared.Replace("{ \"taskStorage\"", "{ \"isProduction\": false, \"taskStorage\"") })
        {
            using var folder = new SettingsFolder(shared, Laptop.Replace("\"isProduction\": false, ", ""));
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(folder.Load));
            Expect.That(problem.Message.Contains("laptop.json does not say if this place is production") && problem.Message.Contains("\"isProduction\": true"), $"what to write into which file, but it says: {problem.Message}");
        }
    }

    private static async Task ProductionNeedsSpeed()
    {
        using var fast = new SettingsFolder(Shared, Laptop.Replace("false", "true"));
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(fast.Load));
        Expect.That(problem.Message.Contains("maxRecordsPerSecond") && problem.Message.Contains("Begin with 2000"), $"the setting and a first value, but it says: {problem.Message}");
        using var slow = new SettingsFolder(Shared, Laptop.Replace("false", "true").Replace("\"recordsPerBatch\": 500", "\"recordsPerBatch\": 500, \"maxRecordsPerSecond\": 2000"));
        Expect.That(slow.Load().Settings.IsProduction, "production with a highest speed to be right");
    }

    private static async Task PlacesStayApart()
    {
        const string server = "\"type\": \"oracle\", \"connection\": \"Data Source=oracle-p1:1521/ORDERS;User Id=app;Password=secret\"";
        const string search = "\"search\": { \"type\": \"elasticsearch\", \"connection\": \"https://search-p1:9200\" }";
        const string index = ", \"indices\": { \"orders\": { \"dataSource\": \"search\", \"readAlias\": \"read-orders\", \"names\": [{ \"pattern\": \"orders-{version}\" }] } }";
        const string kafka = "\"kafka\": { \"type\": \"kafka\", \"connection\": \"kafka-1:9092,kafka-2:9092\" }";
        const string topic = ", \"topics\": { \"events\": { \"dataSource\": \"kafka\", \"topic\": \"orders\" } }";
        var cases = new (string Name, string Load, string Production, string? Problem)[]
        {
            ("the same login", $"\"db\": {{ {server} }}", $"\"db\": {{ {server} }}", "db in laptop and db in prod1 are the same: oracle-p1:1521/orders as app"),
            ("the same login, that production only reads for now", $"\"db\": {{ {server} }}", $"\"db\": {{ {server}, \"readOnly\": true }}", "db in laptop and db in prod1 are the same"),
            ("production by another name", $"\"prod-db\": {{ {server} }}", $"\"db\": {{ {server} }}", "prod-db in laptop and db in prod1 are the same"),
            ("production that is only read", $"\"prod-db\": {{ {server}, \"readOnly\": true }}", $"\"db\": {{ {server} }}", null),
            ("load that production only reads", $"\"db\": {{ {server} }}", $"\"load-db\": {{ {server}, \"readOnly\": true }}", null),
            ("another user", $"\"db\": {{ {server.Replace("app", "pbar")} }}", $"\"db\": {{ {server} }}", null),
            ("the same index", search + "} " + index + ", \"x\": {", search + "} " + index + ", \"x\": {", "orders in laptop and orders in prod1 are the same: https://search-p1:9200 read-orders"),
            ("the same cluster with another index", search + "} " + index.Replace("read-orders", "load-orders") + ", \"x\": {", search + "} " + index + ", \"x\": {", null),
            ("the same topic", kafka + "} " + topic + ", \"x\": {", kafka.Replace("kafka-1:9092,", "") + "} " + topic + ", \"x\": {", "events in laptop and events in prod1 are the same: kafka-2:9092 orders"),
            ("this computer", $"\"db\": {{ {server.Replace("oracle-p1", "localhost")} }}", $"\"db\": {{ {server.Replace("oracle-p1", "localhost")} }}", null),
        };
        foreach (var (name, load, production, expected) in cases)
        {
            using var folder = new SettingsFolder("{ \"taskStorage\": \"tasks\" }", Describe(load, isProduction: false), ("prod1", Describe(production, isProduction: true)));
            if (expected is null)
            {
                folder.Load();
                continue;
            }
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(folder.Load));
            Expect.That(problem.Message.Contains(expected) && problem.Message.Contains("'laptop' is not production") && !problem.Message.Contains("secret="), $"'{expected}' for {name}, but it says: {problem.Message}");
            Environment.SetEnvironmentVariable("KUBERNETES_SERVICE_HOST", "10.0.0.1");
            try { folder.Load(); }
            finally { Environment.SetEnvironmentVariable("KUBERNETES_SERVICE_HOST", null); }
        }

        static string Describe(string sources, bool isProduction) =>
            $"{{ \"isProduction\": {(isProduction ? "true, \"execution\": { \"maxRecordsPerSecond\": 2000 }" : "false")}, \"dataSources\": {{ \"tasks\": {{ \"type\": \"sqlite\", \"connection\": \"tasks.db\" }}, {sources} }} }}".Replace(", \"x\": { } }", " }");
    }

    private static async Task MissingLoginIsNamed()
    {
        foreach (var settings in new[] { new DataSourceSettings { Type = "oracle", SecretFile = "nowhere/login" }, new DataSourceSettings { Type = "oracle", Connection = "a", PasswordFile = "nowhere/login" } })
        {
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(() => settings.ReadConnectionText() + settings.ReadPassword()));
            Expect.That(problem.Message.Contains("missing") && problem.Message.Contains(Path.GetFullPath("nowhere/login")), $"the file in the message, but it is: {problem.Message}");
        }
    }

    private static Task EverySettingIsExplained()
    {
        var paths = SettingsCatalog.List().Select(setting => setting.Path).ToHashSet();
        foreach (var type in typeof(PlatformSettings).Assembly.GetTypes().Where(type => type.Namespace?.StartsWith(typeof(PlatformSettings).Namespace!, StringComparison.Ordinal) == true && type.IsClass && type.Name.EndsWith("Settings", StringComparison.Ordinal) && type != typeof(LoadedSettings)))
            foreach (var property in type.GetProperties())
                Expect.That(paths.Any(path => path.EndsWith(JsonNamingPolicy.CamelCase.ConvertName(property.Name), StringComparison.Ordinal)), $"{type.Name}.{property.Name} to have a description");
        if (Environment.Version.Major > 8) Expect.That(SettingsSchema.Create().ToJsonString().Contains("Most records per second of the whole run"), "the description in the help for editors");
        return Task.CompletedTask;
    }

    private static Task TypesAreFound()
    {
        var types = new ServiceCollection().AddLogging().AddDataSourceTypes().BuildServiceProvider().GetServices<IDataSourceType>().Select(type => type.Name).ToHashSet();
        Expect.That(types.IsSupersetOf(["oracle", "elasticsearch", "api", "sqlite", "files"]), $"all types, but there is {string.Join(", ", types)}");
        return Task.CompletedTask;
    }

    private static Task VariantReplacesSources()
    {
        var script = new ScriptDescription("test", "test") { Variants = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["archive"] = new Dictionary<string, string> { ["orders-db"] = "archive-db" } } };
        var variant = VariantChoice.Read(new CommandArguments(["run", "--variant", "archive"]), script);
        Expect.Equal(("archive", "archive-db", "crm"), (variant.Name, variant.Names.Resolve("orders-db"), variant.Names.Resolve("crm")), "variant and names");
        var direct = VariantChoice.Read(new CommandArguments(["run", "--use", "orders-db=archive-db"]), script);
        Expect.Equal("orders-db=archive-db", direct.Name, "name of a direct replacement");
        Expect.Equal(null, VariantChoice.Read(new CommandArguments(["run"]), script).Name, "name without a variant");
        using var folder = new SettingsFolder(Shared, Laptop);
        var catalog = new DataSourceCatalog(folder.Load().Settings, variant.Names, new ServiceCollection().AddLogging().AddDataSourceTypes().BuildServiceProvider().GetServices<IDataSourceType>());
        catalog.Connect<SqlDatabase>("orders-db");
        Expect.Equal("archive-db", catalog.UsedNames.Single(), "data source that was really used");
        return Task.CompletedTask;
    }

    private static Task UnusedReplacementIsRefused()
    {
        var names = VariantChoice.Read(new CommandArguments(["run", "--use", "ordres-db=archive-db"]), null).Names;
        names.Resolve("orders-db");
        return Expect.Throws<UserDecisionNeededException>(() => Task.Run(names.EnsureAllUsed));
    }
}
