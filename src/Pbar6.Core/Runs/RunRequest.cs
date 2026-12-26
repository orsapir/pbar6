using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed record RunRequest(string? Name = null, bool StartNew = false, int? FirstRecords = null)
{
    public TimeWindow Window { get; init; } = TimeWindow.Everything;

    public bool MustHaveDates { get; init; }

    public bool KeepOldValues { get; init; }

    public bool CostIsAccepted { get; init; }

    public bool SizeIsAccepted { get; init; }

    public void EnsureHoldsRecords()
    {
        if (FirstRecords < 1) throw new UserDecisionNeededException("A small run needs at least one record, such as --first 10. Nothing was started.");
    }

    public void EnsureHasDates()
    {
        if (MustHaveDates && Window is not { From: not null, Until: not null }) throw new UserDecisionNeededException("""
            A new run always needs both dates, so that it never changes more than you want. Add --from and --until, such as: --from 2026-12-01 --until 2026-12-08
            The first moment counts, the last one does not. Nothing was started.
            """);
    }
}
