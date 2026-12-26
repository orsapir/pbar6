using Microsoft.Extensions.Logging;
using Pbar6.Core.Checking;
using Pbar6.Core.Histories;
using Pbar6.Core.Planning;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed class ChangeExamples(ILogger<ChangeExamples> logger)
{
    private const int MostRecords = 10;
    private const int MostFields = 10;

    private int shown;

    public void Show(ChangePlan plan, IReadOnlySet<string> writtenIds)
    {
        foreach (var record in plan.Histories.Where(history => writtenIds.Contains(history.Id)).GroupBy(history => history.Id).TakeWhile(_ => Interlocked.Increment(ref shown) <= MostRecords))
            logger.LogInformation("Changed record {Record}. {Changes}", record.Key, string.Join(". ", record.Select(Describe)));
    }

    private static string Describe(RecordHistory history)
    {
        if (history.AddedByRun) return $"{history.Target}: added";
        var fields = history.Fields.Take(MostFields).Select(field => $"{field.Key} {ValueMeaning.Show(field.Value.ValueBeforeRun)} -> {ValueMeaning.Show(field.Value.PlannedValues[^1])}");
        var others = history.Fields.Count > MostFields ? $", and {history.Fields.Count - MostFields} more fields" : "";
        return $"{history.Target}: {string.Join(", ", fields)}{others}";
    }
}
