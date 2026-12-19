namespace Pbar6.Kafka.Topics.Looking;

public sealed record LookedMessage(string? Key, int Partition, JsonObject? Body);
