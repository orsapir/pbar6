using Pbar6.Core.Execution.Load;
using Pbar6.Kafka.Connecting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Kafka.Watching;

public sealed class ConsumerLoadSignals(PlatformSettings settings, DataSourceCatalog dataSources) : ILoadSignals
{
    private const string KafkaTypeName = "kafka";

    public IReadOnlyList<ILoadSignal> FindAll() =>
        (from name in dataSources.UsedNames
         where string.Equals(settings.FindDataSource(name).Type, KafkaTypeName, StringComparison.OrdinalIgnoreCase)
         let cluster = dataSources.ConnectExactly<KafkaCluster>(name)
         from topic in cluster.OpenedTopics
         from consumer in topic.Consumers
         select (ILoadSignal)new ConsumerLagSignal(cluster, topic.Topic, consumer.Key, consumer.Value)).ToList();
}
