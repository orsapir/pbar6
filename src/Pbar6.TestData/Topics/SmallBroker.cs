using Confluent.Kafka;

namespace Pbar6.TestData.Topics;

public sealed class SmallBroker : IDisposable
{
    private static readonly TimeSpan LongestStart = TimeSpan.FromSeconds(10);

    private readonly IProducer<Null, Null> host;

    public SmallBroker()
    {
        var config = new ProducerConfig { BootstrapServers = "replaced-by-the-small-broker:1" };
        config.Set("test.mock.num.brokers", "1");
        host = new ProducerBuilder<Null, Null>(config).SetLogHandler((_, _) => { }).Build();
        using var admin = new DependentAdminClientBuilder(host.Handle).Build();
        var broker = admin.GetMetadata(LongestStart).Brokers[0];
        Address = $"{broker.Host}:{broker.Port}";
    }

    public string Address { get; }

    public void Dispose() => host.Dispose();
}
