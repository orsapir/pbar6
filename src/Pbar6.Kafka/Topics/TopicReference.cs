using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Storing.Reading;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.References;

namespace Pbar6.Kafka.Topics;

public sealed record TopicReference(string Topic) : ITargetReference
{
    public StoredTopicReference<TRow> Stored<TRow>() where TRow : class => new(Topic);

    public IRecordTarget Connect(PlatformConnections connections, ConnectedSource source)
    {
        var settings = connections.FindTopic(Topic);
        var cluster = connections.Connect<KafkaCluster>(settings.DataSource);
        cluster.Remember(settings);
        return new SendOnlyTarget(new KafkaTopic(Topic, settings, cluster));
    }

    public string FindDataSource(PlatformConnections connections) => connections.FindTopic(Topic).DataSource;
}
