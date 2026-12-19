using Confluent.Kafka;
using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Storing.Capturing;
using Pbar6.Kafka.Storing.Reading;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Kafka.Topics;
using Pbar6.Scripting;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Data.Topics;
using Pbar6.Scripting.Flows;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.TestData.Topics;

namespace Pbar6.Tests.World.Topics;

public sealed class TopicWorld : IAsyncDisposable
{
    public const string StoreTable = "ORDER_EVENTS_LOG";
    public const string ScriptName = "order-events";

    private const string RealAddress = "localhost:9092";

    private static readonly IReadOnlyDictionary<string, string> QuickRestart = new Dictionary<string, string> { ["session.timeout.ms"] = "6000" };

    private readonly SmallBroker? broker;

    private TopicWorld(TestWorld inner, SmallBroker? broker)
    {
        (Inner, this.broker) = (inner, broker);
        Address = broker?.Address ?? RealAddress;
        Topic = "test." + Guid.NewGuid().ToString("N")[..10];
        Settings = new TopicSettings { DataSource = "kafka", Topic = Topic, Store = new MessageStoreSettings { DataSource = "orders-db", Table = StoreTable } };
    }

    public TestWorld Inner { get; }

    public string Address { get; }

    public string Topic { get; }

    public TopicSettings Settings { get; }

    public StoredMessageSource Stored => new(Inner.OrderDatabase, StoreTable);

    public MessageLog Log => new(Inner.OrderDatabase, StoreTable);

    public static async Task<TopicWorld> Create(int orderCount, IEnumerable<Order>? earlierEvents = null, Partitioner partitioner = Partitioner.Murmur2Random)
    {
        var inner = await TestWorld.Create(orderCount);
        var world = new TopicWorld(inner, TestWorld.UsesRealDatabases ? null : new SmallBroker());
        if (TestWorld.UsesRealDatabases) await RealTopics.CreateEmpty(world.Address, world.Topic);
        await MessageTable.ForStore(inner.OrderDatabase, StoreTable).Create(CancellationToken.None);
        await OrderEvents.Send(world.Address, world.Topic, earlierEvents ?? MadeUpData.CreateOrders(40, 99), partitioner);
        return world;
    }

    public static FlowDefinition<Order> SendEvents() => Reflow.Table<Order>("ORDERS").Send(Connect(), order => new { order.OrderId, order.CustomerId, Country = MadeUpData.CountryOf(order.CustomerId), order.Kind, order.Amount, order.CreatedAt }).Definition;

    public static TopicReference Connect() => new(ScriptName);

    public KafkaCluster ConnectCluster() => new("kafka", new DataSourceSettings { Type = "kafka", Connection = Address, Options = broker is null ? new Dictionary<string, string>() : QuickRestart }, NullLogger.Instance);

    public IRecordTarget ConnectTarget(TopicSettings? settings = null) => new SendOnlyTarget(new KafkaTopic(ScriptName, settings ?? Settings, ConnectCluster()));

    public ReflowScript CreateScript(FlowDefinition<Order> definition, TopicSettings? settings = null)
    {
        var rowFormat = new SqlValueFormat(Inner.OrderDatabase.Dialect).SerializerOptions;
        var source = new SqlRecordSource(Inner.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null));
        IRecordTarget[] targets = [ConnectTarget(settings)];
        return new ReflowScript(ScriptName, "version 1", source, targets, new TypedRecordComputation<Order>(definition, [], targets, rowFormat), definition.Mode, new HashSet<string>());
    }

    public async Task<RunInfo> Run(ReflowScript script, IExecutionObserver? observer = null, ExecutionSettings? settings = null)
    {
        var engine = Inner.CreateEngine(script, settings, observer);
        return await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
    }

    public MessageCapture CreateCapture(TopicSettings? settings = null) =>
        new(ConnectCluster(), settings ?? Settings, Log, new RetryPolicy(new Backoff(TestWorld.QuickSettings), NullLogger<RetryPolicy>.Instance), NullLogger<MessageCapture>.Instance);

    public Task<IReadOnlyList<ReceivedMessage>> ReadAll() => TopicContent.ReadAll(Address, Topic);

    public async Task<DateTimeOffset> FindLastSending() =>
        DateTimeOffset.FromUnixTimeMilliseconds(await Inner.OrderDatabase.Query(session => session.ReadNumber($"select max(SENT_AT) from {StoreTable}"), CancellationToken.None));

    public async ValueTask DisposeAsync()
    {
        if (broker is null) await RealTopics.Delete(Address, Topic);
        broker?.Dispose();
        await Inner.DisposeAsync();
    }
}
