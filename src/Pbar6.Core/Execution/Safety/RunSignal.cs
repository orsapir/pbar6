namespace Pbar6.Core.Execution.Safety;

public sealed class RunSignal
{
    private volatile bool stopRequested;

    public bool MayContinue => !stopRequested;

    public void RequestStop() => stopRequested = true;
}
