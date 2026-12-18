using Pbar6.Elasticsearch.Requests;
using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Endpoints;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Sql.Access;
using Pbar6.TestData.Indices;

namespace Pbar6.Tests.World.Databases;

public sealed class LocalDatabases : IWorldDatabases
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "pbar6-tests", Guid.NewGuid().ToString("N"));

    public LocalDatabases(IStandInFaults faults)
    {
        Directory.CreateDirectory(folder);
                Orders = SqliteConnector.Connect(Path.Combine(folder, "orders.db"));
        Customers = SqliteConnector.Connect(Path.Combine(folder, "crm.db"));
        var documents = new DocumentStore();
        Index = new StandInOrderIndex(documents);
        Search = new ElasticsearchClient(new HttpClient(new StandInMessageHandler(new StandInApi(documents, faults))) { BaseAddress = new Uri("http://stand-in/") });
    }

    public SqlDatabase Orders { get; }

    public SqlDatabase Customers { get; }

    public ElasticsearchClient Search { get; }

    public IOrderIndex Index { get; }

    public ValueTask DisposeAsync()
    {
        SqliteHandlePool.CloseIdle(folder);
        Directory.Delete(folder, true);
        return ValueTask.CompletedTask;
    }
}
