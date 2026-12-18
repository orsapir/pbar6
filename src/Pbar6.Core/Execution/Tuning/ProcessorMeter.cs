using System.Diagnostics;

namespace Pbar6.Core.Execution.Tuning;

public sealed class ProcessorMeter : IProcessorMeter
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private TimeSpan lastProcessorTime = Environment.CpuUsage.TotalTime;
    private TimeSpan lastClockTime;

    public double ReadUsageSinceLastCall()
    {
        var (processorTime, clockTime) = (Environment.CpuUsage.TotalTime, clock.Elapsed);
        var usage = (processorTime - lastProcessorTime) / (clockTime - lastClockTime) / Environment.ProcessorCount;
        (lastProcessorTime, lastClockTime) = (processorTime, clockTime);
        return usage;
    }
}
