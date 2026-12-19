using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Sources;

namespace Pbar6.Scripting.Computation.Lookups;

public sealed class SourceRowLookup(string table, Type rowType, IRecordReader source, JsonSerializerOptions rowFormat) : IRowLookup
{
    public int MostSampleRecords => int.MaxValue;

    public DataUse Use => new(table, FieldUsage.Reads, rowFormat.ListFields(rowType), source as IInspectableFields);

    public string DescribeMissing(string? key) => key is null ? $"the record has no key for {table}" : $"{table} has no row {key}";

    public async Task<IReadOnlyDictionary<string, LookupResult>> Find(IReadOnlyCollection<string> keys, CancellationToken cancellation) =>
        (await source.ReadByIds(keys, cancellation)).ToDictionary(record => record.Id, record => new LookupResult(record.Fields.Deserialize(rowType, rowFormat)));
}
