using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Execution.Workers;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Running;

public static class LeaseTests
{
    private static readonly TimeSpan ShortLease = TimeSpan.FromMilliseconds(300);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a chunk that a living worker gave up is taken by another worker", GivenUpChunkIsTaken),
        new("a chunk that a living worker holds stays with it", HeldChunkStays),
        new("the clock of the database counts in milliseconds", DatabaseClockIsExact),
        new("an old lease on a chunk does not count after the chunk was claimed again", OldLeaseDoesNotCount),
        new("a process claims only as many chunks as it works on", ClaimsOnlyWhatItWorksOn),
    ];

    private static async Task GivenUpChunkIsTaken()
    {
        await using var world = await TestWorld.Create(60);
        var (run, chunks) = await ClaimAs(world, "first", 2);
        for (var beat = 0; beat < 6; beat++)
        {
            await world.Storage.Workers.RenewLeases(run.Id, "first", [chunks[0].Number], ShortLease, CancellationToken.None);
            await Task.Delay(ShortLease / 4);
        }
        var taken = await world.Storage.Chunks.Claim(run, "second", 100, ShortLease, CancellationToken.None);
        Expect.That(taken.Any(chunk => chunk.Number == chunks[1].Number), "the chunk that was given up to be free");
    }

    private static async Task HeldChunkStays()
    {
        await using var world = await TestWorld.Create(60);
        var (run, chunks) = await ClaimAs(world, "first", 2);
        for (var beat = 0; beat < 6; beat++)
        {
            var renewed = await world.Storage.Workers.RenewLeases(run.Id, "first", [chunks[0].Number], ShortLease, CancellationToken.None);
            Expect.That(renewed.SetEquals([chunks[0].Number]), "only the held chunk to be renewed");
            await Task.Delay(ShortLease / 4);
        }
        var taken = await world.Storage.Chunks.Claim(run, "second", 100, ShortLease, CancellationToken.None);
        Expect.That(taken.All(chunk => chunk.Number != chunks[0].Number), "the held chunk to stay with its worker");
    }

    private static async Task DatabaseClockIsExact()
    {
        await using var world = await TestWorld.Create(1);
        var readings = new List<long>();
        for (var reading = 0; reading < 12; reading++)
        {
            readings.Add(await world.OrderDatabase.Query(session => session.ReadNumber($"select {session.Dialect.CurrentTimeInMilliseconds} from ORDERS"), CancellationToken.None));
            await Task.Delay(30);
        }
        var difference = Math.Abs(readings[^1] - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        Expect.That(difference < 60_000, $"a clock close to the clock of this computer, but they differ by {difference} ms");
        Expect.That(readings.Distinct().Count() > 6 && readings.SequenceEqual(readings.Order()), $"different and growing times, but there is {string.Join(", ", readings)}");
    }

    private static Task OldLeaseDoesNotCount()
    {
        var leases = new LeaseHolder(new ExecutionSettings());
        var oldChunk = new Chunk(1, 7, RunPhase.Work, KeyRange.Everything, null, null, 1, "version 1");
        var newChunk = oldChunk with { LeaseNumber = 2 };
        leases.Hold(oldChunk, leases.Now);
        leases.Hold(newChunk, leases.Now);
        leases.Release(oldChunk);
        leases.EnsureHeld(newChunk);
        return Expect.Throws<Core.Problems.ChunkLostException>(() => Task.Run(() => leases.EnsureHeld(oldChunk)));
    }

    private static async Task ClaimsOnlyWhatItWorksOn()
    {
        await using var world = await TestWorld.Create(400);
        var run = await world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var settings = TestWorld.QuickSettings with { ParallelBatches = 32 };
        var feeder = new ChunkFeeder(run, WorkerIdentity.CreateForThisProcess(), world.Storage.Runs, world.Storage.Chunks, new LeaseHolder(settings), new BatchGate(2), settings);
        await feeder.TakeNext(CancellationToken.None);
        var left = await world.Storage.Chunks.Claim(run, "second", 100, settings.Lease, CancellationToken.None);
        Expect.Equal(400 / settings.RecordsPerChunk - 2, left.Count, "chunks left for other processes");
    }

    private static async Task<(RunInfo Run, IReadOnlyList<Chunk> Chunks)> ClaimAs(TestWorld world, string worker, int count)
    {
        var run = await world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None);
        return (run, await world.Storage.Chunks.Claim(run, worker, count, ShortLease, CancellationToken.None));
    }
}
