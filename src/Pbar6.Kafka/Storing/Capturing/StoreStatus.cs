using Pbar6.Kafka.Storing.Tables;

namespace Pbar6.Kafka.Storing.Capturing;

public sealed record StoreStatus(long Stored, long Waiting, IReadOnlyList<MessageGap> Gaps);
