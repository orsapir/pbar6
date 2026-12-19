using Confluent.Kafka;
using Pbar6.Elasticsearch.Documents;
using Pbar6.TestData.Orders;

namespace Pbar6.TestData.Topics;

public static class OrderEvents
{
    public static JsonObject ToEvent(Order order) => (JsonObject)JsonSerializer.SerializeToNode(
        new { order.OrderId, order.CustomerId, Country = MadeUpData.CountryOf(order.CustomerId), order.Kind, order.Amount, order.CreatedAt },
        ElasticsearchValueFormat.Default.SerializerOptions)!;

    public static Task Send(string address, string topic, IEnumerable<Order> orders, Partitioner partitioner = Partitioner.Murmur2Random) =>
        SendBodies(address, topic, orders.Select(order => (order.OrderId.ToString(), (string?)ToEvent(order).ToJsonString())), partitioner);

    public static async Task SendBodies(string address, string topic, IEnumerable<(string Key, string? Body)> messages, Partitioner partitioner = Partitioner.Murmur2Random)
    {
        using var producer = new ProducerBuilder<string, string?>(new ProducerConfig { BootstrapServers = address, Partitioner = partitioner, Acks = Acks.All }).SetValueSerializer(new TextOrNothing()).Build();
        await Task.WhenAll(messages.Select(message => producer.ProduceAsync(topic, new Message<string, string?> { Key = message.Key, Value = message.Body })));
    }

    private sealed class TextOrNothing : ISerializer<string?>
    {
        public byte[]? Serialize(string? text, SerializationContext context) => text is null ? null : System.Text.Encoding.UTF8.GetBytes(text);
    }
}
