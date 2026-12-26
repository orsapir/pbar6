using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;

namespace Pbar6.Core.Checking;

public sealed class SecondPassChecker(ReflowScript script)
{
    public async Task<IReadOnlyList<Difference>> FindDifferences(IReadOnlyList<Wish> wishes, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation)
    {
        var differences = new List<Difference>();
        if (wishes.Count == 0) return differences;
        var historyByPosition = histories.ToDictionary(history => history.Position);
        foreach (var target in script.Targets)
        {
            var stored = await target.ReadByIds(wishes.Select(wish => wish.Id).ToList(), FieldSelection.WholeRecord, cancellation);
            foreach (var wish in wishes)
                differences.AddRange(Compare(target, wish, stored.GetValueOrDefault(wish.Id), historyByPosition.GetValueOrDefault(new HistoryPosition(target.Name, wish.Id))));
        }
        return differences;
    }

    private IEnumerable<Difference> Compare(IRecordTarget target, Wish wish, StoredRecord? stored, RecordHistory? history)
    {
        var wanted = wish as WantedRecord;
        if (stored is null)
            return wanted is not null && (target is ISendOnlyTarget || (script.MayAddRecords && target is not ISourceBoundTarget)) ? [new Difference(target.Name, wish.Id, Difference.WholeRecord, "not there", "there")] : [];
        if (stored.Problem is not null)
            return wanted is null && history is null ? [] : [new Difference(target.Name, wish.Id, Difference.WholeRecord, stored.Problem, "there once")];

        var expected = target is ISendOnlyTarget ? wanted?.FieldsByTarget[target.Name] ?? [] : SelectExpectedFields(target.Name, wanted, history);
        return FindWrongValues(target, wish.Id, expected, stored.Fields).Concat(history is null ? [] : FindLeftovers(target.Name, wanted, expected, stored.Fields, history));
    }

    private JsonObject SelectExpectedFields(string target, WantedRecord? wanted, RecordHistory? history)
    {
        var existingRecordsStayAsTheyAre = script.Mode == WriteMode.InsertMissing && history?.AddedByRun != true;
        return wanted is null || existingRecordsStayAsTheyAre ? [] : wanted.FieldsByTarget[target];
    }

    private static IEnumerable<Difference> FindWrongValues(IRecordTarget target, string id, JsonObject expected, JsonObject stored) =>
        from field in expected
        let expectedValue = target.ValueFormat.AsStored(field.Value)
        where ValueMeaning.Differs(stored[field.Key], expectedValue)
        select new Difference(target.Name, id, field.Key, ValueMeaning.Show(stored[field.Key]), ValueMeaning.Show(expectedValue));

    private static IEnumerable<Difference> FindLeftovers(string target, WantedRecord? wanted, JsonObject expected, JsonObject stored, RecordHistory history)
    {
        if (history.AddedByRun)
            return wanted is null && history.Fields.All(field => StillHoldsPlannedValue(field.Value, stored[field.Key]))
                ? [new Difference(target, history.Id, Difference.WholeRecord, "still there", "removed")]
                : [];

        return history.Fields
            .Where(field => !expected.ContainsKey(field.Key) && StillHoldsPlannedValue(field.Value, stored[field.Key]) && ValueMeaning.Differs(field.Value.ValueBeforeRun, stored[field.Key]))
            .Select(field => new Difference(target, history.Id, field.Key, ValueMeaning.Show(stored[field.Key]), ValueMeaning.Show(field.Value.ValueBeforeRun)));
    }

    private static bool StillHoldsPlannedValue(FieldHistory field, JsonNode? stored) => field.PlannedValues.Any(planned => !ValueMeaning.Differs(planned, stored));
}
