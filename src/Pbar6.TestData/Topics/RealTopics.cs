using Confluent.Kafka;
using Confluent.Kafka.Admin;

namespace Pbar6.TestData.Topics;

public static class RealTopics
{
    private const int Partitions = 4;
    private const int MostTries = 30;
    private static readonly TimeSpan PauseBetweenTries = TimeSpan.FromMilliseconds(500);

    public static async Task CreateEmpty(string address, string topic, IDictionary<string, string>? settings = null)
    {
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = address }).Build();
        await Delete(admin, topic);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = Partitions, ReplicationFactor = 1, Configs = settings is null ? null : new Dictionary<string, string>(settings) }]);
                return;
            }
            catch (CreateTopicsException) when (attempt < MostTries)
            {
                await Task.Delay(PauseBetweenTries);
            }
        }
    }

    public static async Task Delete(string address, string topic)
    {
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = address }).Build();
        await Delete(admin, topic);
    }

    private static async Task Delete(IAdminClient admin, string topic)
    {
        try { await admin.DeleteTopicsAsync([topic]); }
        catch (DeleteTopicsException) { }
    }
}
