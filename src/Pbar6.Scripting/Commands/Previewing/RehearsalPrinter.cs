using System.Globalization;
using Pbar6.Core.Planning;
using Pbar6.Core.Rehearsing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Previewing;

public sealed class RehearsalPrinter(ICommandOutput output)
{
    private const int MostValuesShown = 4;
    private const int FewValues = 12;

    public void Print(RehearsalReport report)
    {
        output.Show($"Rehearsed {report.Records:N0} of {report.SourceRecords:N0} records, taken from everywhere. Nothing was written.");
        ShowCount(report, "would change", report.CountOf(Verdict.NeedsChange));
        ShowCount(report, "already right", report.CountOf(Verdict.AlreadyRight));
        ShowCount(report, "filtered by the script", report.CountOf(Verdict.Filtered));
        foreach (var (target, count) in report.MissingByTarget) ShowCount(report, $"not there in {target}", count);
        ShowCount(report, "would fail", report.CountOf(Verdict.Failed));
        foreach (var field in report.Fields) ShowField(report, field);
        foreach (var failure in report.Failures) output.Show($"  FAILS {failure.Count:N0} times, for example record {failure.ExampleId}: {failure.ExampleReason}");
        output.Show($"A run reads all {report.SourceRecords:N0} records, in {report.TasksOfRun:N0} {(report.TasksOfRun == 1 ? "task" : "tasks")}.");
    }

    private void ShowField(RehearsalReport report, FieldSummary field)
    {
        output.Show($"  {field.Target}: {field.Name}, {field.Changed:N0} changes{(field.Filled == field.Changed ? ", all were empty before" : $", {field.Filled:N0} were empty before")}");
        if (field.Emptied > 0) output.Show($"      LOOK: {field.Emptied:N0} would become empty ({Share(field.Emptied, report.Records)})");
        if (field.Smallest is { } smallest) output.Show($"      from {smallest} to {field.Largest}");
        var distinct = field.HasMoreValuesThanCounted ? $"more than {field.DistinctValues:N0}" : $"{field.DistinctValues:N0}";
        output.Show(field.DistinctValues <= FewValues
            ? $"      values: {ListValues(field, FewValues)}"
            : $"      {distinct} different values, most often {ListValues(field, MostValuesShown)}");
        foreach (var (id, before, after) in field.Examples) output.Show($"      record {id}: {before} -> {after}");
    }

    private void ShowCount(RehearsalReport report, string name, long count)
    {
        if (count > 0) output.Show($"  {count,10:N0}  {name} ({Share(count, report.Records)})");
    }

    private static string ListValues(FieldSummary field, int most) => string.Join(", ", field.MostCommonValues.Take(most).Select(value => $"{value.Value} {Share(value.Count, field.Changed)}"));

    private static string Share(long part, long whole) => (part / (double)whole).ToString("0.#%", CultureInfo.InvariantCulture);
}
