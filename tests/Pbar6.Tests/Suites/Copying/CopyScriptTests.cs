using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Scripting.Variants;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;
using Pbar6.Tool.Templates;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tests.Suites.Copying;

public static class CopyScriptTests
{
    private const string Shared = """{ "taskStorage": "orders-db" }""";
    private const string Place = """
        {
          "isProduction": false,
          "dataSources": {
            "orders-db": { "type": "sqlite", "connection": "a.db" },
            "other-orders-db": { "type": "sqlite", "connection": "b.db", "readOnly": true },
            "search": { "type": "elasticsearch", "connection": "http://localhost:1" }
          },
          "indices": {
            "orders": { "dataSource": "search", "readAlias": "read-orders", "idField": "orderId" },
            "other-orders": { "dataSource": "search", "readAlias": "other-read-orders", "idField": "orderId" }
          }
        }
        """;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a new script that copies documents needs no record", DocumentsNeedNoRecord),
        new("a new script that copies rows names every column and accepts empty values", RowsNameEveryColumn),
        new("a new check compares whole documents, or every column of a table", CheckComparesEverything),
    ];

    private static async Task DocumentsNeedNoRecord()
    {
        using var folder = new SettingsFolder(Shared, Place);
        var files = await CreateFiles(folder, "--copy", "other-orders", "--index", "orders");
        Expect.Equal("Program.cs copy.csproj script.json", string.Join(' ', files.Keys.Order(StringComparer.Ordinal)), "files");
        Expect.Equal("return await Reflow.From(Index(\"other-orders\"))\n    .Update(Index(\"orders\"), document => document)\n    .InsertMissing()\n    .Run(args);\n", files["Program.cs"], "script");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => CreateFiles(folder, "--copy", "nowhere", "--index", "orders"))).Message.Contains("nowhere"), "an unknown index to be refused by name");
    }

    private static async Task RowsNameEveryColumn()
    {
        using var folder = new SettingsFolder(Shared, Place);
        var other = SqliteConnector.Connect("b.db");
        await new OrderTables(other, other).CreateAndFill(MadeUpData.CreateOrders(30, 1).ToList(), CancellationToken.None);
        var files = await CreateFiles(folder, "--copy", "other-orders-db/ORDERS", "--table", "orders-db/ORDERS_NEW");
        foreach (var file in new[] { "a.db", "b.db" }) SqliteHandlePool.CloseIdle(file);
        Expect.That(files["Program.cs"].Contains(".Update(Database(\"orders-db\").Table<Order>(\"ORDERS_NEW\"), order => order)") && files["Program.cs"].Contains(".DateField(order => order.CreatedAt)"), $"the other table and the date, but it is: {files["Program.cs"]}");
        foreach (var property in typeof(Order).GetProperties()) Expect.That(files["Order.cs"].Contains($" {property.Name} {{"), $"{property.Name} in the record");
        Expect.That(files["Order.cs"].Contains("public long OrderId") && files["Order.cs"].Contains("public decimal? Amount") && files["Order.cs"].Contains("public string? Kind"), $"an ID and values that may be empty, but it is: {files["Order.cs"]}");
    }

    private static async Task CheckComparesEverything()
    {
        using var folder = new SettingsFolder(Shared, Place);
        var documents = await CreateFiles(folder, "--compare", "other-orders", "--index", "orders");
        Expect.Equal("return await Hermeticity.Chain<JsonObject>(\"copy\")\n    .From(Index(\"other-orders\"), document => document)\n    .Then(Index(\"orders\"), document => document)\n    .Run(args);\n", documents["Program.cs"], "check of documents");
        var other = SqliteConnector.Connect("b.db");
        await new OrderTables(other, other).CreateAndFill(MadeUpData.CreateOrders(30, 1).ToList(), CancellationToken.None);
        var rows = await CreateFiles(folder, "--compare", "other-orders-db/ORDERS", "--table", "orders-db/ORDERS");
        foreach (var file in new[] { "a.db", "b.db" }) SqliteHandlePool.CloseIdle(file);
        Expect.Equal("""
            return await Hermeticity.Chain<Order>("copy")
                .From(Database("other-orders-db").Table<Order>("ORDERS"), order => order, date: order => order.CreatedAt)
                .Then(Database("orders-db").Table<Order>("ORDERS"), order => order, date: order => order.CreatedAt)
                .Run(args);

            """, rows["Program.cs"], "check of rows");
        foreach (var property in typeof(Order).GetProperties()) Expect.That(rows["Order.cs"].Contains($" {property.Name} {{"), $"{property.Name} in the record");
    }

    private static async Task<Dictionary<string, string>> CreateFiles(SettingsFolder folder, params string[] options)
    {
        var settings = folder.Load().Settings;
        var types = new ServiceCollection().AddLogging().AddDataSourceTypes().BuildServiceProvider().GetServices<IDataSourceType>();
        var templates = new ScriptTemplates(new TableDescriber(settings, new DataSourceCatalog(settings, SourceNames.AsWritten, types)));
        return (await templates.CreateFiles("copy", new ScriptDescription("test", "test"), new CommandArguments(["new", "copy", .. options]))).ToDictionary(file => file.FileName, file => file.Content);
    }
}
