namespace Pbar6.Core.Execution.Tuning;

public sealed class WorkMeter
{
    private long records;

    public long Records => Interlocked.Read(ref records);

    public void Add(long count) => Interlocked.Add(ref records, count);
}
