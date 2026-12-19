using Confluent.Kafka;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Kafka.Topics.Looking;

namespace Pbar6.Kafka.Storing.Capturing;

public sealed class MessageReader(string topic, string? idField)
{
    public StoredMessage Read(ConsumeResult<byte[], byte[]> message)
    {
        var key = ReadText(message, message.Message.Key, "key");
        var body = ReadText(message, message.Message.Value, "body");
        return new StoredMessage(message.Partition.Value, message.Offset.Value, message.Message.Timestamp.UnixTimestampMs, FindRecordId(message, key), key, body);
    }

    private string? FindRecordId(ConsumeResult<byte[], byte[]> message, string? key) =>
        idField is null || message.Message.Value is null ? key : MessageText.TryParse(message.Message.Value) is { } body ? FieldPath.Read(body, idField)?.ToString() : null;

    private string? ReadText(ConsumeResult<byte[], byte[]> message, byte[]? bytes, string part) => bytes is null
        ? null
        : MessageText.TryRead(bytes) ?? throw new UserDecisionNeededException($"The {part} of message {message.Partition.Value}:{message.Offset.Value} in {topic} is not text, so it was not copied. It may be Avro or Protobuf, which pbar6 can't read.");
}
