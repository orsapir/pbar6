namespace Pbar6.Kafka.Storing.Tables;

public sealed record MessageGap(int Partition, long From, long To);
