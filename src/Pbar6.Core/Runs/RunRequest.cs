using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed record RunRequest(string? Name = null, bool StartNew = false, int? FirstRecords = null)
{
    public TimeWindow Window { get; init; } = TimeWindow.Everything;

    public bool KeepOldValues { get; init; }

    public bool CostIsAccepted { get; init; }
}
