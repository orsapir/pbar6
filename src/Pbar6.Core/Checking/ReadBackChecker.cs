using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Checking;

public sealed class ReadBackChecker
{
    public async Task<IReadOnlyList<Difference>> FindDifferences(ITargetReader target, IReadOnlyList<RecordChange> changes, CancellationToken cancellation)
    {
        if (changes.Count == 0) return [];
        var fields = FieldSelection.Only(changes.SelectMany(change => change.NewValues.Select(field => field.Key).Concat(change.FieldsToDrop)));
        var stored = await target.ReadByIds(changes.Select(change => change.Id).ToList(), fields, cancellation);
        return changes.SelectMany(change => Compare(target.Name, change, stored.GetValueOrDefault(change.Id))).ToList();
    }

    private static IEnumerable<Difference> Compare(string target, RecordChange change, StoredRecord? stored)
    {
        if (change.Kind == ChangeKind.Remove)
            return stored is null ? [] : [new Difference(target, change.Id, Difference.WholeRecord, "still there", "removed")];
        if (stored is null)
            return [new Difference(target, change.Id, Difference.WholeRecord, "not there", "there")];

        return change.NewValues
            .Concat(change.FieldsToDrop.Select(name => KeyValuePair.Create(name, (JsonNode?)null)))
            .Where(field => ValueMeaning.Differs(stored.Fields[field.Key], field.Value))
            .Select(field => new Difference(target, change.Id, field.Key, ValueMeaning.Show(stored.Fields[field.Key]), ValueMeaning.Show(field.Value)));
    }
}
