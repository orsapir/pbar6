namespace Pbar6.Core.Execution.Tuning;

public sealed class BatchGate(int limit)
{
    private readonly Lock synchronization = new();
    private TaskCompletionSource changed = CreateSignal();
    private int currentLimit = limit;
    private int inside;
    private int waitingAlone;

    public int Limit
    {
        get { lock (synchronization) return currentLimit; }
    }

    public void ChangeLimit(int newLimit)
    {
        lock (synchronization)
        {
            currentLimit = Math.Max(1, newLimit);
            AnnounceChange();
        }
    }

    public Task<IDisposable> EnterShared(CancellationToken cancellation) => Enter(() => waitingAlone == 0 && inside < currentLimit, 1, cancellation);

    public async Task<IDisposable> EnterAlone(CancellationToken cancellation)
    {
        lock (synchronization) waitingAlone++;
        try
        {
            return await Enter(() => inside == 0, int.MaxValue / 2, cancellation);
        }
        finally
        {
            lock (synchronization)
            {
                waitingAlone--;
                AnnounceChange();
            }
        }
    }

    private async Task<IDisposable> Enter(Func<bool> mayEnter, int seats, CancellationToken cancellation)
    {
        while (true)
        {
            Task nextChange;
            lock (synchronization)
            {
                if (mayEnter())
                {
                    inside += seats;
                    return new Exit(() => Leave(seats));
                }
                nextChange = changed.Task;
            }
            await nextChange.WaitAsync(cancellation);
        }
    }

    private void Leave(int seats)
    {
        lock (synchronization)
        {
            inside -= seats;
            AnnounceChange();
        }
    }

    private void AnnounceChange()
    {
        var announced = changed;
        changed = CreateSignal();
        announced.SetResult();
    }

    private static TaskCompletionSource CreateSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed class Exit(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
