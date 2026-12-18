using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Core.Values;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Flows;

namespace Pbar6.Scripting.Computation;

public sealed class TypedRecordComputation<TRow>(FlowDefinition<TRow> definition, IReadOnlyList<IRowLookup> lookups, IReadOnlyList<IRecordTarget> targets, JsonSerializerOptions rowFormat) : IComputationWithMemory
    where TRow : class
{
    private const int LargestSample = 4_000;

    private readonly RowComputer<TRow> computer = new(definition, lookups, rowFormat);

    public int MostSampleRecords => lookups.Select(lookup => lookup.MostSampleRecords).Append(LargestSample).Min();

    public IRecordComputation RememberAnswersOf(long runId, IAnswerMemory memory) =>
        new TypedRecordComputation<TRow>(definition, lookups.Select(lookup => lookup is ILookupWithMemory forgetful ? forgetful.RememberAnswersOf(runId, memory) : lookup).ToList(), targets, rowFormat);

    public IReadOnlyCollection<string> ListWrittenFields(string target)
    {
        var format = targets.Single(candidate => candidate.Name == target).ValueFormat.SerializerOptions;
        return definition.WrittenFields.Select(field => format.FindName(field.Property)).ToList();
    }

    public async Task<IReadOnlyList<Wish>> Compute(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) =>
        (await computer.Compute(records, cancellation)).Select(row => row.FinalWish ?? ToWantedRecord(row)).ToList();

    public async Task<IReadOnlyList<string>> FindIdsUnsafeToRepeat(IReadOnlyList<SourceRecord> records, CancellationToken cancellation)
    {
        if (!targets.Any(target => target is ISourceBoundTarget)) return [];
        var firstResults = (await ComputeSuccessfully(records, cancellation)).ToDictionary(row => row.Record.Id);
        var changedRecords = firstResults.Values.Select(row => row.Record with { Fields = ApplyTo(row.Record.Fields, row.Fields) }).ToList();
        var secondResults = await ComputeSuccessfully(changedRecords, cancellation);
        return secondResults
            .Where(second => !JsonValues.AreSame(Serialize(firstResults[second.Record.Id].Fields, rowFormat), Serialize(second.Fields, rowFormat)))
            .Select(second => second.Record.Id)
            .ToList();
    }

    private async Task<IEnumerable<ComputedRow>> ComputeSuccessfully(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) =>
        (await computer.Compute(records, cancellation)).Where(row => row.FinalWish is null);

    private WantedRecord ToWantedRecord(ComputedRow row) => new(
        row.Record.Id,
        targets.ToDictionary(target => target.Name, target => Serialize(row.Fields, target.ValueFormat.SerializerOptions)),
        definition.Mode == WriteMode.UpdateExisting ? new Dictionary<string, JsonObject>() : targets.ToDictionary(target => target.Name, target => SerializeWholeRecord(row, target)));

    private JsonObject SerializeWholeRecord(ComputedRow row, IRecordTarget target)
    {
        var format = target.ValueFormat.SerializerOptions;
        if (definition.Targets.Count > 0) return Serialize(row.Fields, format);
        var changedRow = ApplyTo(row.Record.Fields, row.Fields).Deserialize<TRow>(rowFormat);
        return (JsonObject)JsonSerializer.SerializeToNode(changedRow, format)!;
    }

    private JsonObject ApplyTo(JsonObject recordFields, IReadOnlyList<ComputedField> computedFields)
    {
        var changed = (JsonObject)recordFields.DeepClone();
        foreach (var (name, value) in Serialize(computedFields, rowFormat)) changed[name] = value?.DeepClone();
        return changed;
    }

    private static JsonObject Serialize(IReadOnlyList<ComputedField> fields, JsonSerializerOptions format) =>
        new(fields.Select(field => KeyValuePair.Create(
            format.FindName(field.Field.Property),
            JsonSerializer.SerializeToNode(field.Value, field.Field.Property.PropertyType, format))));
}
