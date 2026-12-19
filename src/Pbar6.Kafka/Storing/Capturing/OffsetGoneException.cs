namespace Pbar6.Kafka.Storing.Capturing;

public sealed class OffsetGoneException(int partition) : Exception($"The next message of partition {partition} is gone.")
{
    public int Partition => partition;
}
