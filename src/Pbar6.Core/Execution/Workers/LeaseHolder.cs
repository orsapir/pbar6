using System.Collections.Concurrent;
using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Execution.Workers;

public sealed class LeaseHolder(ExecutionSettings settings)
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly ConcurrentDictionary<long, HeldLease> leases = [];

    public TimeSpan Now => clock.Elapsed;

    public IReadOnlyCollection<long> HeldChunks => leases.Where(lease => !IsExpired(lease.Value)).Select(lease => lease.Key).ToList();

    public void Hold(Chunk chunk, TimeSpan claimStartedAt) => leases[chunk.Number] = new HeldLease(chunk.LeaseNumber, claimStartedAt + settings.SafeLease);

    public void Release(Chunk chunk)
    {
        if (leases.TryGetValue(chunk.Number, out var lease) && lease.Number == chunk.LeaseNumber) leases.TryRemove(KeyValuePair.Create(chunk.Number, lease));
    }

    public void Refresh(IEnumerable<long> askedFor, IReadOnlySet<long> renewed, TimeSpan renewalStartedAt)
    {
        foreach (var number in askedFor)
        {
            if (!leases.TryGetValue(number, out var lease)) continue;
            if (renewed.Contains(number)) leases.TryUpdate(number, lease with { SafeUntil = renewalStartedAt + settings.SafeLease }, lease);
            else leases.TryRemove(KeyValuePair.Create(number, lease));
        }
    }

    public void EnsureHeld(Chunk chunk)
    {
        if (!leases.TryGetValue(chunk.Number, out var lease) || lease.Number != chunk.LeaseNumber || IsExpired(lease)) throw new ChunkLostException(chunk.Number);
    }

    private bool IsExpired(HeldLease lease) => clock.Elapsed > lease.SafeUntil;

    private sealed record HeldLease(long Number, TimeSpan SafeUntil);
}
