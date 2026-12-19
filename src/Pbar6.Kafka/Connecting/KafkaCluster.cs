using System.Collections.Concurrent;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Data.Topics;
using Partitioner = Confluent.Kafka.Partitioner;

namespace Pbar6.Kafka.Connecting;

public sealed class KafkaCluster(string name, DataSourceSettings settings, ILogger logger) : IDisposable
{
    public const string LookingGroup = "pbar6-looks";

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(15);
    private const int LongestSendMilliseconds = 60_000;
    private const int MostMessagesWaiting = 1_000_000;

    private readonly ConcurrentDictionary<Partitioner, Lazy<IProducer<string, string>>> producers = [];
    private readonly ConcurrentDictionary<string, TopicSettings> openedTopics = [];
    private readonly Lazy<ClientConfig> connection = new(() => ConnectionConfig.Create(settings));

    public string Name => name;

    public IEnumerable<TopicSettings> OpenedTopics => openedTopics.Values;

    public void Remember(TopicSettings topic) => openedTopics[topic.Topic] = topic;

    public IProducer<string, string> FindProducer(Partitioner partitioner)
    {
        var producer = producers.GetOrAdd(partitioner, _ => new Lazy<IProducer<string, string>>(() => CreateProducer(partitioner)));
        return producer.Value;
    }

    public void Forget(Partitioner partitioner) => producers.TryRemove(partitioner, out _);

    public ConsumerBuilder<byte[], byte[]> PrepareConsumer(string group, Action<ConsumerConfig>? change = null)
    {
        var config = new ConsumerConfig(new ClientConfig(new Dictionary<string, string>(connection.Value))) { GroupId = group, EnableAutoCommit = false, EnableAutoOffsetStore = false, AutoOffsetReset = AutoOffsetReset.Error };
        change?.Invoke(config);
        return new ConsumerBuilder<byte[], byte[]>(config).SetLogHandler((_, message) => Log(message)).SetErrorHandler((_, error) => logger.LogDebug("{Cluster}: {Problem}", name, error.Reason));
    }

    public Task<int> CountServers(CancellationToken cancellation) => Look(consumer => ReadMetadata(consumer, null).Brokers.Count, cancellation);

    public Task<IReadOnlyList<int>> FindPartitions(string topic, CancellationToken cancellation) => Look(consumer => FindPartitions(consumer, topic), cancellation);

    public Task<T> Look<T>(Func<IConsumer<byte[], byte[]>, T> work, CancellationToken cancellation, string group = LookingGroup) => Task.Run(() =>
    {
        using var consumer = PrepareConsumer(group).Build();
        return KafkaProblems.Translate(name, () => work(consumer));
    }, cancellation);

    public static IReadOnlyList<int> FindPartitions(IConsumer<byte[], byte[]> consumer, string topic)
    {
        var description = ReadMetadata(consumer, topic).Topics.SingleOrDefault(candidate => candidate.Topic == topic);
        return description is null || description.Error.IsError ? [] : description.Partitions.Select(partition => partition.PartitionId).Order().ToList();
    }

    public static WatermarkOffsets ReadWatermarks(IConsumer<byte[], byte[]> consumer, string topic, int partition) => consumer.QueryWatermarkOffsets(new TopicPartition(topic, partition), LongestWait);

    public void Dispose()
    {
        foreach (var producer in producers.Values.Where(producer => producer.IsValueCreated)) producer.Value.Dispose();
    }

    private static Metadata ReadMetadata(IConsumer<byte[], byte[]> consumer, string? topic)
    {
        using var admin = new DependentAdminClientBuilder(consumer.Handle).Build();
        return topic is null ? admin.GetMetadata(LongestWait) : admin.GetMetadata(topic, LongestWait);
    }

    private IProducer<string, string> CreateProducer(Partitioner partitioner)
    {
        var config = new ProducerConfig(new ClientConfig(new Dictionary<string, string>(connection.Value)))
        {
            Acks = Acks.All,
            Partitioner = partitioner,
            MessageTimeoutMs = LongestSendMilliseconds,
            QueueBufferingMaxMessages = MostMessagesWaiting,
        };
        if (!config.Any(setting => setting.Key == "enable.idempotence")) config.EnableIdempotence = true;
        return new ProducerBuilder<string, string>(config).SetLogHandler((_, message) => Log(message)).SetErrorHandler((_, error) => logger.LogDebug("{Cluster}: {Problem}", name, error.Reason)).Build();
    }

    private void Log(LogMessage message) => logger.LogDebug("{Cluster}: {Message}", name, message.Message);
}
