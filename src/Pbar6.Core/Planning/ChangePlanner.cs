using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Formats;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Planning;

public sealed class ChangePlanner(ReflowScript script, TargetPlanner targetPlanner, FormatGuard formatGuard)
{
    public ChangePlan Plan(IReadOnlyList<Wish> wishes, TargetSnapshot snapshot)
    {
        var plan = new ChangePlan(script.Targets.Select(target => target.Name));
        foreach (var wish in wishes) plan.Decide(wish.Id, PlanRecord(plan, wish, snapshot));
        return plan;
    }

    private RecordDecision PlanRecord(ChangePlan plan, Wish wish, TargetSnapshot snapshot)
    {
        if (wish is FailedRecord failed) return new RecordDecision(Verdict.Failed, failed.Reason);
        var isTouched = wish is WantedRecord || script.Targets.Any(target => snapshot.FindHistory(target.Name, wish.Id) is not null);
        if (isTouched && FindStoredProblem(wish.Id, snapshot) is { } problem) return new RecordDecision(Verdict.Failed, problem);

        var wanted = wish as WantedRecord;
        var targetPlans = script.Targets.Select(target => (target.Name, Plan: PlanTarget(target, wanted, wish.Id, snapshot))).ToList();
        if (targetPlans.FirstOrDefault(entry => entry.Plan.IsLeftover).Name is { } leftIn) return new RecordDecision(Verdict.Failed, DeletePermission.ExplainLeftover(leftIn, isGoneFromSource: false));
        var changes = targetPlans.Where(entry => entry.Plan.Change is not null).Select(entry => (Target: entry.Name, Change: entry.Plan.Change!, entry.Plan.History)).ToList();
        if (FindUnknownFormat(changes.Select(entry => (entry.Target, entry.Change))) is { } unknownFormat) return new RecordDecision(Verdict.Failed, unknownFormat);

        foreach (var (target, change, history) in changes) plan.AddChange(target, change, history);
        return new RecordDecision(
            JudgeRecord(wanted, targetPlans.Select(entry => entry.Plan).ToList()),
            MissingInTarget: targetPlans.FirstOrDefault(entry => entry.Plan.RecordIsMissing).Name);
    }

    private TargetPlan PlanTarget(IRecordTarget target, WantedRecord? wanted, string id, TargetSnapshot snapshot)
    {
        var history = snapshot.FindHistory(target.Name, id);
        return snapshot.FindRecord(target.Name, id) is { } seen
            ? targetPlanner.PlanExistingRecord(target, wanted, seen, history)
            : targetPlanner.PlanMissingRecord(target, wanted, history);
    }

    private string? FindUnknownFormat(IEnumerable<(string Target, RecordChange Change)> changes) =>
        changes.Select(entry => formatGuard.FindUnknownFormat(entry.Target, entry.Change)).FirstOrDefault(problem => problem is not null);

    private string? FindStoredProblem(string id, TargetSnapshot snapshot) =>
        script.Targets
            .Select(target => (target.Name, snapshot.FindRecord(target.Name, id)?.Problem))
            .Where(entry => entry.Problem is not null)
            .Select(entry => $"{entry.Name}: {entry.Problem}")
            .FirstOrDefault();

    private static Verdict JudgeRecord(WantedRecord? wanted, IReadOnlyList<TargetPlan> plans)
    {
        if (plans.Any(plan => plan.Change is not null)) return Verdict.NeedsChange;
        if (wanted is null) return Verdict.Filtered;
        return plans.Any(plan => plan.WrittenByThisRun) ? Verdict.WrittenByThisRun : Verdict.AlreadyRight;
    }
}
