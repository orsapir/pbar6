using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Kafka.Connecting;

public sealed class KafkaType(ILoggerFactory loggers) : IDataSourceTypeOf<KafkaCluster>
{
    public string Name => "kafka";

    public string Description => "Kafka. 'connection' is the list of servers, such as kafka-1:9092,kafka-2:9092. 'options' takes every setting of librdkafka, such as security.protocol";

    public KafkaCluster Connect(string name, DataSourceSettings settings) => new(name, settings, loggers.CreateLogger<KafkaCluster>());

    public async Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation)
    {
        using var cluster = Connect(name, settings);
        return ServerDescription.Unknown($"Kafka with {await cluster.CountServers(cancellation)} servers");
    }
}
