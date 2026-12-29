using Pbar6.Core.Execution.Safety;
using Pbar6.Elasticsearch.Reindexing.Comparing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Tool.Commands.Data;

public sealed class ComparisonPrinter(ICommandOutput output)
{
    private const int MostExamples = 3;

    public void Print(ComparisonResult result, string oldIndex, string newIndex)
    {
        output.Show(result.AreEqual ? $"EQUAL. Documents in both: {result.Documents:N0}" : $"NOT EQUAL. Documents that differ: {result.Differences.Count:N0}. Documents in {oldIndex}: {result.Documents:N0}");
        foreach (var group in result.Differences.GroupBy(difference => difference.Kind).OrderBy(group => group.Key))
            output.Show($"  {group.Count(),10:N0}  {Describe(group.Key, newIndex)}, for example {string.Join(", ", group.Take(MostExamples).Select(difference => difference.Id))}");
    }

    public void Print(RepairResult result, string newIndex, string repairCommand)
    {
        if (!result.IsDone) output.Show($"NOT EQUAL after {result.Repaired:N0} repairs. Something keeps changing one of the indices.");
        else if (result.AreEqual) output.Show($"EQUAL: {result.Documents:N0} documents, {result.Repaired:N0} repaired");
        else output.Show($"REPAIRED: {result.Repaired:N0} documents. {result.OnlyInNew.Count:N0} are only in {newIndex}, for example {string.Join(", ", result.OnlyInNew.Take(MostExamples))}. They are still there, because pbar never deletes by itself. When they should go: {repairCommand} --{DeletePermission.Option}");
    }

    public void PrintNextStep(string? objection, string repairCommand, string newIndex)
    {
        output.Show("Nothing was changed.");
        output.Show(objection is null
            ? $"To make {newIndex} equal, before the switch: {repairCommand}"
            : $"It can't be repaired here. {objection}");
    }

    private static string Describe(DifferenceKind kind, string newIndex) => kind switch
    {
        DifferenceKind.MissingInNew => $"are missing in {newIndex}",
        DifferenceKind.OtherValues => "have other values",
        _ => $"are only in {newIndex}. A repair leaves them there, and only --{DeletePermission.Option} deletes them",
    };
}
