using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;
using Pbar6.Scripting;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Flows;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables;
using Pbar6.Sql.Tables.Partitions;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Sql.Storage.Tables;
using Pbar6.Tests.World.Databases;

namespace Pbar6.Tests.World;

public sealed class TestWorld : IAsyncDisposable
{
    private const string DatabasesVariable = "PBAR6_TEST_DATABASES";

    private readonly IWorldDatabases databases;

    private TestWorld(IWorldDatabases databases, IReadOnlyList<Order> orders)
    {
        this.databases = databases;
        Tables = new OrderTables(databases.Orders, databases.Customers);
        Storage = TestServices.CreateStorage(databases.Orders);
        OriginalOrders = orders.ToDictionary(order => order.OrderId.ToString());
    }

    public static bool UsesRealDatabases { get; } = Environment.GetEnvironmentVariable(DatabasesVariable) == "real";

    public static RunRequest KeepingOldValues { get; } = new() { KeepOldValues = true, CostIsAccepted = true };

    public OrderTables Tables { get; }

    public IOrderIndex Index => databases.Index;

    public ElasticsearchClient Search => databases.Search;

    public SqlDatabase OrderDatabase => databases.Orders;

    public TaskStorage Storage { get; }

    public bool CutsByTime { get; set; }

    public IReadOnlyDictionary<string, Order> OriginalOrders { get; }

    public static ExecutionSettings QuickSettings { get; } = new()
    {
        ParallelBatches = 3,
        TunesItself = false,
        RecordsPerChunk = 20,
        RecordsPerBatch = 5,
        Lease = TimeSpan.FromSeconds(20),
        PollInterval = TimeSpan.FromMilliseconds(5),
        FirstPause = TimeSpan.FromMilliseconds(1),
        AllowUndo = true,
    };

    public static async Task<TestWorld> Create(int orderCount, int seed = 1, IStandInFaults? faults = null)
    {
        var orders = MadeUpData.CreateOrders(orderCount, seed).ToList();
        var world = new TestWorld(UsesRealDatabases && faults is null ? await RealDatabases.Create() : new LocalDatabases(faults ?? new NoFaults()), orders);
        await world.Tables.CreateAndFill(orders, CancellationToken.None);
        await TaskTables.ForRuns(world.OrderDatabase).Create(CancellationToken.None);
        await world.Index.CreateIndex(world.Index.MainIndex);
        await world.Index.Fill(world.Index.MainIndex, orders);
        return world;
    }

    public static FlowDefinition<Order> FillCountry() => Reflow.Table<Order>("ORDERS")
        .Join(Connections.Database("crm").Table<Customer>("CUSTOMERS"), order => order.CustomerId)
        .Set(order => order.Country, (_, customer) => customer.Country)
        .Definition;

    public static FlowDefinition<Order> Define(Func<Flow<Order>, Flow<Order>> describe) => describe(Reflow.Table<Order>("ORDERS")).Definition;

    public ReflowScript CreateScript(FlowDefinition<Order> definition, string version = "version 1", string name = "orders-country", ITargetValueFormat? searchFormat = null, bool onlyIndex = false, bool writesToNextIndex = false, ElasticsearchIndex? index = null)
    {
        var rowFormat = new SqlValueFormat(databases.Orders.Dialect).SerializerOptions;
        var mapping = TableMappingFactory.Create(typeof(Order), "ORDERS", null);
        var source = new SqlRecordSource(databases.Orders, mapping, CutsByTime ? new PartitionGuide(databases.Orders, mapping, "CREATED_AT") : null);
        IRecordTarget search = new ElasticsearchTarget("search", index ?? ConnectIndex(writesToNextIndex), searchFormat ?? ElasticsearchValueFormat.Default);
        IRecordTarget[] targets = onlyIndex ? [search] : [search, new SqlRecordTarget("orders-db", databases.Orders, mapping, source)];
        var customers = new SourceRowLookup("CUSTOMERS", typeof(Customer), new SqlRecordSource(databases.Customers, TableMappingFactory.Create(typeof(Customer), "CUSTOMERS", null)), rowFormat);
        IRowLookup[] lookups = [.. definition.Joins.Select(_ => customers)];
        return new ReflowScript(name, version, source, targets, new TypedRecordComputation<Order>(definition, lookups, targets, rowFormat), definition.Mode, new HashSet<string>());
    }

    public ElasticsearchIndex ConnectIndex(bool writesToNextIndex = false, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? schemas = null)
    {
        var naming = new IndexNaming([new IndexNameRule(new IndexNamePattern(Index.NamePattern))]);
        var knownSchemas = new IndexSchemas(naming, schemas ?? NewSchema.Schemas);
        var family = new IndexFamilyReader(Search, Index.ReadAlias, naming);
        IWriteFollower follower = writesToNextIndex ? new NextIndexFollower(new CurrentDocumentCopier(Search, family, knownSchemas), knownSchemas) : new NoFollower();
        return new ElasticsearchIndex(Search, Index.ReadAlias, family, knownSchemas, follower, new SamePlaceForAll(Search, Index.ReadAlias, null));
    }

    public ReflowEngine CreateEngine(AssembledScript script, ExecutionSettings? settings = null, IExecutionObserver? observer = null, ILoadSignals? load = null) =>
        TestServices.CreateForRun(script, databases.Orders, settings ?? QuickSettings, observer ?? new SilentObserver(), load).GetRequiredService<ReflowEngine>();

    public ReflowEngine CreateEngine(ReflowScript script, ExecutionSettings? settings = null, IExecutionObserver? observer = null) =>
        CreateServices(script, settings, observer).GetRequiredService<ReflowEngine>();

    public IServiceProvider CreateServices(ReflowScript script, ExecutionSettings? settings = null, IExecutionObserver? observer = null, ILoggerProvider? log = null) =>
        TestServices.CreateForRun(new AssembledScript(script), databases.Orders, settings ?? QuickSettings, observer ?? new SilentObserver(), log: log);

    public async Task<RunInfo> RunToEnd(ReflowScript script, ExecutionSettings? settings = null, bool startNew = false, bool keepOldValues = false)
    {
        var engine = CreateEngine(script, settings);
        return await engine.WorkOn(await engine.OpenOrJoin((keepOldValues ? KeepingOldValues : new RunRequest()) with { StartNew = startNew }, CancellationToken.None), CancellationToken.None);
    }

    public Task<RunReport> ReportOn(RunInfo run) => Storage.Reports.Create(run.Id, CancellationToken.None);

    public Task ExecuteSql(string sql) => databases.Orders.Change(session => session.Execute(sql), CancellationToken.None);

    public Task<IReadOnlyDictionary<string, JsonObject>> ReadDocuments() => Index.ReadAll(Index.MainIndex);

    public Task<IReadOnlyDictionary<string, Order>> ReadOrders() => Tables.ReadAll(CancellationToken.None);

    public ValueTask DisposeAsync() => databases.DisposeAsync();
}
