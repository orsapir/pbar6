using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Reindexing.Comparing;
using Pbar6.Elasticsearch.Reindexing.Following;

namespace Pbar6.Tests.World;

public static class IndexComparisons
{
    private static readonly TimeSpan TimeForWritesToArrive = TimeSpan.FromMilliseconds(10);

    public static IndexComparison Create(TestWorld world) => new(world.Search, world.ConnectIndex().Schemas, new SortField("orderId", true), TimeForWritesToArrive);

    public static RepairGuard CreateGuard(TestWorld world) => new(world.ConnectIndex().Family);

    public static IndexRepair CreateRepair(TestWorld world) => new(Create(world), new CurrentDocumentCopier(world.Search, world.ConnectIndex().Family, world.ConnectIndex().Schemas), CreateGuard(world));
}
