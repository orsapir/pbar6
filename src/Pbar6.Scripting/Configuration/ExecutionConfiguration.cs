using System.ComponentModel;
using Pbar6.Core.Execution;

namespace Pbar6.Scripting.Configuration;

public sealed record ExecutionConfiguration
{
    private static readonly ExecutionSettings Defaults = new();

    [Description("Most records per second of the whole run, all pods together. Empty means no limit")]
    public int? MaxRecordsPerSecond { get; init; }

    [Description("Most batches that one process works on at the same time")]
    public int ParallelBatches { get; init; } = Defaults.ParallelBatches;

    [Description("True lets a process find the best number of parallel batches itself")]
    public bool TunesItself { get; init; } = Defaults.TunesItself;

    [Description("Records that are read and written together")]
    public int RecordsPerBatch { get; init; } = Defaults.RecordsPerBatch;

    [Description("Largest size of a batch in megabytes. Protects the memory")]
    public int MegabytesPerBatch { get; init; } = (int)(Defaults.BytesPerBatch / Megabyte);

    [Description("Records in one chunk. A chunk is what a worker takes, and what is repeated when it dies")]
    public int RecordsPerChunk { get; init; } = Defaults.RecordsPerChunk;

    [Description("A run or a comparison with more records than this shows its size first, and starts only with --accept-size. 0 always asks")]
    public long AskAboveRecords { get; init; } = Defaults.AskAboveRecords;

    [Description("A run with more tasks than this is a lot for one computer. pbar then suggests 'pbar deploy', and never starts it by itself. A task has recordsPerChunk records")]
    public int DeployAboveTasks { get; init; } = Defaults.DeployAboveTasks;

    [Description("Seconds until the chunk of a silent worker goes to another one")]
    public double LeaseSeconds { get; init; } = Defaults.Lease.TotalSeconds;

    [Description("A run stops when more records than this failed, and also more than openPercentBeforeStop")]
    public int OpenRecordsBeforeStop { get; init; } = Defaults.OpenRecordsBeforeStop;

    [Description("Percent of failed records above which a run stops")]
    public int OpenPercentBeforeStop { get; init; } = Defaults.OpenPercentBeforeStop;

    [Description("True lets a run keep its old values, so that it can be undone. Leave it out: a wrong run is corrected with the right script, and keeping old values is expensive")]
    public bool AllowUndo { get; init; } = Defaults.AllowUndo;

    [Description("Seconds between two looks at the Grafana panels")]
    public double SecondsBetweenLoadChecks { get; init; } = Defaults.LoadInterval.TotalSeconds;

    private const int Megabyte = 1_000_000;

    public ExecutionSettings ToExecutionSettings() => Defaults with
    {
        MaxRecordsPerSecond = MaxRecordsPerSecond,
        ParallelBatches = ParallelBatches,
        TunesItself = TunesItself,
        RecordsPerBatch = RecordsPerBatch,
        BytesPerBatch = (long)MegabytesPerBatch * Megabyte,
        RecordsPerChunk = RecordsPerChunk,
        AskAboveRecords = AskAboveRecords,
        DeployAboveTasks = DeployAboveTasks,
        Lease = TimeSpan.FromSeconds(LeaseSeconds),
        OpenRecordsBeforeStop = OpenRecordsBeforeStop,
        OpenPercentBeforeStop = OpenPercentBeforeStop,
        AllowUndo = AllowUndo,
        LoadInterval = TimeSpan.FromSeconds(SecondsBetweenLoadChecks),
    };
}
