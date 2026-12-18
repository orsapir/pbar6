namespace Pbar6.Core.Execution.Load;

public sealed class SpeedGovernor(int maxRecordsPerSecond)
{
    private const double SpeedUp = 1.2;
    private const double SlowDown = 0.7;
    private const double SafeShare = 0.1;

    private double recordsPerSecond = maxRecordsPerSecond / 2.0;
    private bool isPaused;

    public double Decide(IReadOnlyCollection<LoadLevel> levels)
    {
        if (levels.Contains(LoadLevel.Critical)) isPaused = true;
        else if (levels.Contains(LoadLevel.High)) recordsPerSecond = isPaused ? recordsPerSecond : Math.Max(1, recordsPerSecond * SlowDown);
        else if (levels.Contains(LoadLevel.Unknown)) (isPaused, recordsPerSecond) = (false, Math.Min(recordsPerSecond, maxRecordsPerSecond * SafeShare));
        else (isPaused, recordsPerSecond) = (false, Math.Min(maxRecordsPerSecond, recordsPerSecond * SpeedUp));
        return isPaused ? 0 : recordsPerSecond;
    }
}
