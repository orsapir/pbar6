using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Planning;

public sealed record TargetPlan(RecordChange? Change = null, RecordHistory? History = null, bool WrittenByThisRun = false, bool RecordIsMissing = false, bool IsLeftover = false)
{
    public static readonly TargetPlan NothingToDo = new();
}
