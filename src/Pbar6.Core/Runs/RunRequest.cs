using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Runs;

public sealed record RunRequest(string? Name = null, bool StartNew = false, int? FirstRecords = null)
{
    public TimeWindow Window { get; init; } = TimeWindow.Everything;

    public bool MustHaveDates { get; init; }

    public bool TakesEverything { get; init; }

    public bool KeepOldValues { get; init; }

    public bool MayDelete { get; init; }

    public bool CostIsAccepted { get; init; }

    public bool SizeIsAccepted { get; init; }

    public bool NamesRange => TakesEverything || !Window.IsEverything;

    public void EnsureHoldsRecords()
    {
        if (FirstRecords < 1) throw new UserDecisionNeededException("A small run needs at least one record, such as --first 10. Nothing was started.");
    }

    public void EnsureHasDates()
    {
        if (TakesEverything && !Window.IsEverything) throw new UserDecisionNeededException("Choose one: --from and --until, or --everything. Nothing was started.");
        if (MustHaveDates && !TakesEverything && Window is not { From: not null, Until: not null }) throw new UserDecisionNeededException("""
            A new run always needs a time range, so that it never changes more than you want. Choose one:
            --from 2026-12-01 --until 2026-12-08: these dates. The first moment counts, the last one does not
            --everything: all of time, every record there is, also those without a date
            Nothing was started. Claude Code asks the person which one, and never guesses.
            """);
    }
}
