using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Scripting;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Copying;

public static class DirectionTests
{
    private const string Shared = """{ "taskStorage": "orders-db" }""";
    private const string Place = """
        {
          "isProduction": false,
          "dataSources": {
            "orders-db": { "type": "sqlite", "connection": "a.db" },
            "search": { "type": "elasticsearch", "connection": "http://localhost:1" },
            "other-orders-db": { "type": "sqlite", "connection": "b.db", "readOnly": true },
            "other-search": { "type": "elasticsearch", "connection": "http://localhost:2", "readOnly": true }
          },
          "indices": {
            "orders": { "dataSource": "search", "readAlias": "read-orders", "idField": "orderId" },
            "other-orders": { "dataSource": "other-search", "readAlias": "read-orders", "idField": "orderId" }
          }
        }
        """;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a copy into the place that is only read is refused, for documents and rows", WrongDirectionIsRefused),
        new("a data source for the own tables of pbar6 can't be read only", OwnTablesNeedWriting),
        new("whole documents are refused for a table and for the index that they come from", WholeDocumentsNeedAnotherIndex),
    ];

    private static async Task WrongDirectionIsRefused()
    {
        using var folder = new SettingsFolder(Shared, Place);
        var settings = folder.Load().Settings;
        Assemble(settings, Reflow.From(Connections.Index("other-orders")).Update(Connections.Index("orders"), document => document).InsertMissing());
        Assemble(settings, Reflow.From(Table("other-orders-db")).Update(Table("orders-db"), order => order).InsertMissing());
        await ExpectRefusal(settings, "other-search", Reflow.From(Connections.Index("orders")).Update(Connections.Index("other-orders"), document => document).InsertMissing());
        await ExpectRefusal(settings, "other-orders-db", Reflow.From(Table("orders-db")).Update(Table("other-orders-db"), order => order).InsertMissing());
        await ExpectRefusal(settings, "other-orders-db", Reflow.From(Table("other-orders-db")).Set(order => order.Risk, _ => "high"));
    }

    private static async Task OwnTablesNeedWriting()
    {
        using var folder = new SettingsFolder(Shared.Replace("orders-db", "other-orders-db"), Place);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(folder.Load));
        Expect.That(problem.Message.Contains("readOnly"), $"the reason, but it says: {problem.Message}");
    }

    private static async Task WholeDocumentsNeedAnotherIndex()
    {
        using var folder = new SettingsFolder(Shared, Place);
        var settings = folder.Load().Settings;
        await ExpectRefusal(settings, "Write only the fields that change", Reflow.From(Connections.Index("orders")).Update(Connections.Index("orders"), document => document));
        await ExpectRefusal(settings, "is a table", Reflow.From(Connections.Index("other-orders")).Update(Table("orders-db"), document => document).InsertMissing());
    }

    private static Scripting.References.Tables.TableReference<Order> Table(string database) => Connections.Database(database).Table<Order>("ORDERS");

    private static async Task ExpectRefusal<TRow>(PlatformSettings settings, string reason, Flow<TRow> flow) where TRow : class
    {
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(() => Assemble(settings, flow)));
        Expect.That(problem.Message.Contains(reason), $"'{reason}' in the reason, but it says: {problem.Message}");
    }

    private static void Assemble<TRow>(PlatformSettings settings, Flow<TRow> flow) where TRow : class
    {
        var types = new ServiceCollection().AddLogging().AddDataSourceTypes().BuildServiceProvider().GetServices<IDataSourceType>();
        var connections = new PlatformConnections(settings, SourceNames.AsWritten, new DataSourceCatalog(settings, SourceNames.AsWritten, types), new CalculatedNameParts([]));
        new ScriptAssembler(connections, new ScriptIdentity("copy", "version 1"), SourceNames.AsWritten).Assemble(flow.Definition);
    }
}
