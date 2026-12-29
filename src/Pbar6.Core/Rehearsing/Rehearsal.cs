using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps.Reading;
using Pbar6.Core.Formats;
using Pbar6.Core.Planning;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Rehearsing;

public sealed class Rehearsal(AssembledScript assembled, FieldInspector fields, RetryPolicy retry, ExecutionSettings settings)
{
    private readonly ReflowScript script = assembled.Script;

    private const int RangesToChooseFrom = 200;

    public Task<RehearsalReport> Rehearse(int records, CancellationToken cancellation) => retry.Run(() => RehearseOnce(records, cancellation), cancellation);

    private async Task<RehearsalReport> RehearseOnce(int records, CancellationToken cancellation)
    {
        await fields.EnsureUsable(cancellation);
        var plan = await script.Source.PlanRanges(KeyRange.Everything, settings.RecordsPerChunk, cancellation);
        var tasksOfRun = plan.Ranges.Count;
        if (plan.Ranges.Count < RangesToChooseFrom && plan.RecordCount > 0)
            plan = await script.Source.PlanRanges(KeyRange.Everything, (int)Math.Max(1, plan.RecordCount / RangesToChooseFrom), cancellation);

        var pages = new List<IReadOnlyList<SourceRecord>>();
        await foreach (var page in new SourceSampler(script.Source, settings).ReadFromEverywhere(plan, records, cancellation)) pages.Add(page);
        var planner = new ChangePlanner(script, new TargetPlanner(script, mayDelete: false), new FormatGuard(await LearnFormats(pages, cancellation), script.FieldsWithNewFormat));
        var report = new RehearsalReport(plan.RecordCount, tasksOfRun);
        foreach (var page in pages) await RehearsePage(page, planner, report, cancellation);
        return report;
    }

    private async Task RehearsePage(IReadOnlyList<SourceRecord> page, ChangePlanner planner, RehearsalReport report, CancellationToken cancellation)
    {
        var view = await new ConsistentReader(script).ReadTargetsBeforeSource(page.Select(record => record.Id).ToList(), [], cancellation);
        var changes = planner.Plan(await script.Computation.Compute(view.SourceRecords, cancellation), view.Targets);
        foreach (var (id, decision) in changes.Decisions) report.Add(id, decision);
        foreach (var target in script.Targets)
            foreach (var change in changes.ChangesFor(target.Name))
                report.Add(target.Name, change);
    }

    private async Task<FormatProfile> LearnFormats(IReadOnlyList<IReadOnlyList<SourceRecord>> pages, CancellationToken cancellation)
    {
        var teacher = new FormatTeacher(script);
        foreach (var page in pages) await teacher.LearnFromStored(page.Select(record => record.Id).ToList(), cancellation);
        return await teacher.Finish(cancellation);
    }
}
