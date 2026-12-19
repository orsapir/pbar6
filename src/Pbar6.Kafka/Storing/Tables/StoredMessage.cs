namespace Pbar6.Kafka.Storing.Tables;

public sealed record StoredMessage(int Partition, long Offset, long SentAt, string? RecordId, string? Key, string? Body);
