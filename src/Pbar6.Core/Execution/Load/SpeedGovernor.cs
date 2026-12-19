namespace Pbar6.Core.Execution.Load;

public sealed class SpeedGovernor(int maxRecordsPerSecond)
{
    private const double AddedShare = 0.05;
    private const double CutFactor = 0.5;
    private const double SafeShare = 0.1;
    private const double LowestSpeed = 1;

    private double recordsPerSecond = maxRecordsPerSecond / 2.0;
    private bool isPaused;
    private bool waitsForEffectOfCut;

    public double Decide(IReadOnlyCollection<LoadLevel> levels)
    {
        if (levels.Contains(LoadLevel.Critical)) Pause();
        else if (levels.Contains(LoadLevel.High)) SlowDown();
        else if (levels.Contains(LoadLevel.Unknown)) StayCareful();
        else GoOnFaster();
        return isPaused ? 0 : recordsPerSecond;
    }

    private void Pause()
    {
        if (isPaused) return;
        Cut();
        isPaused = true;
    }

    private void SlowDown()
    {
        if (isPaused) return;
        if (!waitsForEffectOfCut) Cut();
        waitsForEffectOfCut = !waitsForEffectOfCut;
    }

    private void StayCareful()
    {
        if (!isPaused) recordsPerSecond = Math.Min(recordsPerSecond, maxRecordsPerSecond * SafeShare);
    }

    private void GoOnFaster()
    {
        if (!isPaused) recordsPerSecond = Math.Min(maxRecordsPerSecond, recordsPerSecond + maxRecordsPerSecond * AddedShare);
        (isPaused, waitsForEffectOfCut) = (false, false);
    }

    private void Cut() => recordsPerSecond = Math.Max(LowestSpeed, recordsPerSecond * CutFactor);
}
