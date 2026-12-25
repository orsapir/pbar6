using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Flows;
using Pbar6.Scripting.Flows.Rules;

namespace Pbar6.Scripting.Computation;

public sealed class RowComputer<TRow>(FlowDefinition<TRow> definition, IReadOnlyList<IRowLookup> lookups, JsonSerializerOptions rowFormat) where TRow : class
{
    public async Task<IReadOnlyList<ComputedRow>> Compute(IReadOnlyList<SourceRecord> records, CancellationToken cancellation)
    {
        var rows = records.Select(record => new RowInProgress<TRow>(record)).ToList();
        foreach (var row in rows) row.Attempt(() => ReadAndFilter(row));
        foreach (var (join, lookup) in definition.Joins.Zip(lookups))
        {
            await Join(rows, join, lookup, cancellation);
            foreach (var row in rows) row.Attempt(() => FilterJoined(row));
        }
        foreach (var row in rows) row.Attempt(() => (row.Fields, row.Document) = (ComputeFields(row), ComputeDocument(row)));
        return rows.Select(row => row.Finish()).ToList();
    }

    public bool Wants(SourceRecord record)
    {
        var row = new RowInProgress<TRow>(record);
        row.Attempt(() => ReadAndFilter(row));
        return row.FinalWish is not FilteredRecord;
    }

    private void ReadAndFilter(RowInProgress<TRow> row)
    {
        row.Row = row.Record.Fields.Deserialize<TRow>(rowFormat)!;
        if (!definition.IsWanted(row.Row)) row.Filter();
    }

    private void FilterJoined(RowInProgress<TRow> row)
    {
        if (definition.JoinedFilters.Any(filter => filter.JoinCount == row.JoinedRows.Count && !filter.IsWanted(row.Row!, row.JoinedRows))) row.Filter();
    }

    private static async Task Join(IReadOnlyList<RowInProgress<TRow>> rows, JoinDefinition<TRow> join, IRowLookup lookup, CancellationToken cancellation)
    {
        foreach (var row in rows) row.Attempt(() => row.NextKey = join.FindKey(row.Row!, row.JoinedRows));
        var keys = rows.Where(row => row.IsOpen).Select(row => row.NextKey).OfType<string>().Distinct().ToList();
        var results = keys.Count == 0 ? new Dictionary<string, LookupResult>() : await lookup.Find(keys, cancellation);
        foreach (var row in rows.Where(row => row.IsOpen))
        {
            var result = row.NextKey is null ? null : results.GetValueOrDefault(row.NextKey);
            if (result?.Row is null) row.Fail(result?.Problem ?? lookup.DescribeMissing(row.NextKey));
            else row.JoinedRows.Add(result.Row);
        }
    }

    private JsonObject? ComputeDocument(RowInProgress<TRow> row)
    {
        var parts = definition.Rules.Where(rule => rule.ComputeDocument is not null).Select(rule => rule.ComputeDocument!(row.Row!, row.JoinedRows)).ToList();
        return parts.Count == 0 ? null : new JsonObject(parts.SelectMany(part => part).Select(field => KeyValuePair.Create(field.Key, field.Value?.DeepClone())));
    }

    private IReadOnlyList<ComputedField> ComputeFields(RowInProgress<TRow> row) =>
        definition.Rules.SelectMany(rule => rule.Fields.Zip(rule.ComputeValues(row.Row!, row.JoinedRows), (field, value) => new ComputedField(field, value))).ToList();
}
