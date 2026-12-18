using Pbar6.Laptop;
using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Endpoints;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;
using Pbar6.Laptop.Sqlite;
using Pbar6.Sql.Access;
using Pbar6.TestData.Indices;

namespace Pbar6.LaptopServer.Playgrounds;

public sealed class LaptopPlayground : IPlayground
{
    private const int SearchPort = 9201;
    private const string Folder = "laptop-data";

    private readonly DocumentStore documents = new();
    private readonly LocalHttpServer search;

    public LaptopPlayground()
    {
        search = new LocalHttpServer(SearchPort, new StandInApi(documents, new NoFaults()).Answer);
        search.Start();
    }

    public string Description => $"a SQLite file in {Folder} and a stand-in for Elasticsearch on port {SearchPort}";

    public Task<SqlDatabase> CreateEmptyDatabase(string name)
    {
        Directory.CreateDirectory(Folder);
        foreach (var oldFile in Directory.GetFiles(Folder, name + ".db*")) File.Delete(oldFile);
        return Task.FromResult(SqliteConnector.Connect(Path.Combine(Folder, name + ".db")));
    }

    public Task<IOrderIndex> CreateEmptyIndex(string prefix) => Task.FromResult<IOrderIndex>(new StandInOrderIndex(documents, prefix));

    public void Dispose() => search.Dispose();
}
