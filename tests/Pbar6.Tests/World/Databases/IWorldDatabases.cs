using Pbar6.Elasticsearch.Requests;
using Pbar6.Sql.Access;
using Pbar6.TestData.Indices;

namespace Pbar6.Tests.World.Databases;

public interface IWorldDatabases : IAsyncDisposable
{
    SqlDatabase Orders { get; }

    SqlDatabase Customers { get; }

    ElasticsearchClient Search { get; }

    IOrderIndex Index { get; }
}
