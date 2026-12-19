using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data.Topics;

public sealed record TopicSettings
{
    [Description("Name of the Kafka data source")]
    public required string DataSource { get; init; }

    [Description("The real name of the topic")]
    public required string Topic { get; init; }

    [Description("The message field that is the Kafka key, such as customerId. Without it, the key is the record ID")]
    public string? KeyField { get; init; }

    [Description("The message field that holds the record ID. Without it, the Kafka key is the record ID. Only the message store needs it")]
    public string? IdField { get; init; }

    [Description("How a key chooses its partition: murmur2 for Java and Flink, crc32 for C#, or unchecked. Without it, pbar6 finds out from the newest messages")]
    public string? Partitioner { get; init; }

    [Description("How field names are written in messages: camelCase, snake_case or PascalCase")]
    public string FieldNames { get; init; } = "camelCase";

    [Description("Consumer groups that must not fall behind. Runs that send to this topic slow down for them")]
    public IReadOnlyDictionary<string, ConsumerSettings> Consumers { get; init; } = new Dictionary<string, ConsumerSettings>();

    [Description("A table that keeps the messages longer than Kafka does")]
    public MessageStoreSettings? Store { get; init; }
}
