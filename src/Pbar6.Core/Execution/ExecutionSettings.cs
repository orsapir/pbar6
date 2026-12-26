using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Execution;

public sealed record ExecutionSettings
{
    private const int SecondPassPercentOfChunk = 77;
    private const int CopiesOfBatchInMemory = 2;

    public int ParallelBatches { get; init; } = 32;
    public int FirstParallelBatches { get; init; } = 4;
    public bool TunesItself { get; init; } = true;
    public TimeSpan TuningInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan LoadInterval { get; init; } = TimeSpan.FromSeconds(30);
    public int RecordsPerChunk { get; init; } = 45_000;
    public long AskAboveRecords { get; init; } = 1_000_000;
    public int DeployAboveTasks { get; init; } = 10;
    public int RecordsPerBatch { get; init; } = 1_000;
    public long BytesPerBatch { get; init; } = 16_000_000;
    public int? MaxRecordsPerSecond { get; init; }
    public TimeSpan Lease { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan FirstPause { get; init; } = TimeSpan.FromMilliseconds(200);
    public int StartsBeforeCarefulMode { get; init; } = 3;
    public int StartsInCarefulMode { get; init; } = 2;
    public int RoundsPerRecord { get; init; } = 10;
    public int LooksInSecondPass { get; init; } = 6;
    public int OpenRecordsBeforeStop { get; init; } = 100;
    public int OpenPercentBeforeStop { get; init; } = 1;
    public bool AllowUndo { get; init; }

    public int RecordsPerSecondPassChunk => Math.Max(1, RecordsPerChunk * SecondPassPercentOfChunk / 100);

    public TimeSpan HeartbeatInterval => Lease / 4;

    public TimeSpan SafeLease => Lease * 0.8;

    public BatchLimit LimitFor(int records) => new(records, BytesPerBatch);

    public int BatchesAtStart() => TunesItself ? Math.Min(FirstParallelBatches, BatchesThatFitInMemory()) : BatchesThatFitInMemory();

    public int BatchesThatFitInMemory()
    {
        var usableBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2;
        return (int)Math.Clamp(usableBytes / (CopiesOfBatchInMemory * BytesPerBatch), 1, ParallelBatches);
    }
}
