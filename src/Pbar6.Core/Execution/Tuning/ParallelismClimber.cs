namespace Pbar6.Core.Execution.Tuning;

public sealed class ParallelismClimber(int start, int most)
{
    private const double FullProcessor = 0.85;
    private const double WorthwhileGain = 1.05;
    private const double ClimbFactor = 1.6;

    private double bestSpeed;
    private int bestParallelism = start;

    public int Current { get; private set; } = Math.Min(start, most);

    public int Observe(double recordsPerSecond, double processorUsage)
    {
        if (processorUsage > FullProcessor)
        {
            Current = Math.Max(1, Current - Math.Max(1, Current / 8));
        }
        else if (recordsPerSecond > bestSpeed * WorthwhileGain)
        {
            (bestSpeed, bestParallelism) = (recordsPerSecond, Current);
            Current = Math.Min(most, Math.Max(Current + 1, (int)(Current * ClimbFactor)));
        }
        else
        {
            Current = bestParallelism;
        }
        return Current;
    }
}
