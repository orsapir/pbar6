using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Core.Values;
using Pbar6.Scripting.Computation.Copying;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Flows;
using Pbar6.Scripting.References.Indices;
using Pbar6.Sql.Tables;

namespace Pbar6.Scripting.Computation;

public sealed class TypedRecordComputation<TRow>(FlowDefinition<TRow> definition, IReadOnlyList<IRowLookup> lookups, IReadOnlyList<IRecordTarget> targets, JsonSerializerOptions rowFormat) : IComputationWithMemory, IRemembersStructure
    where TRow : class
{
    private const int LargestSample = 4_000;

    private readonly RowComputer<TRow> computer = new(definition, lookups, rowFormat);
    private readonly bool mustCopyExactly = definition.CopiesRows && (definition.Source is TypedIndexReference<TRow> || targets.Any(target => target is OtherTableTarget));

    public int MostSampleRecords => lookups.Select(lookup => lookup.MostSampleRecords).Append(LargestSample).Min();

    public IRecordComputation RememberAnswersOf(long runId, IAnswerMemory memory) =>
        new TypedRecordComputation<TRow>(definition, lookups.Select(lookup => lookup is ILookupWithMemory forgetful ? forgetful.RememberAnswersOf(runId, memory) : lookup).ToList(), targets, rowFormat);

    public void ForgetStructure()
    {
        foreach (var lookup in lookups.OfType<IRemembersStructure>()) lookup.ForgetStructure();
    }

    public IReadOnlyCollection<string> ListWrittenFields(string target)
    {
        var format = targets.Single(candidate => candidate.Name == target).ValueFormat.SerializerOptions;
        return definition.WrittenFields.Select(field => format.FindName(field.Property)).ToList();
    }

    public bool Wants(SourceRecord record) => computer.Wants(record);

    public async Task<IReadOnlyList<Wish>> Compute(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) =>
        (await computer.Compute(records, cancellation)).Select(row => row.FinalWish ?? RefuseTwin(row.Record) ?? RefuseLoss(row.Record) ?? ToWantedRecord(row)).ToList();

    public async Task<IReadOnlyList<string>> FindIdsUnsafeToRepeat(IReadOnlyList<SourceRecord> records, CancellationToken cancellation)
    {
        if (!targets.Any(target => target is ISourceBoundTarget)) return [];
        var firstResults = (await ComputeSuccessfully(records, cancellation)).ToDictionary(row => row.Record.Id);
        var changedRecords = firstResults.Values.Select(row => row.Record with { Fields = ApplyTo(row.Record.Fields, row) }).ToList();
        var secondResults = await ComputeSuccessfully(changedRecords, cancellation);
        return secondResults
            .Where(second => !JsonValues.AreSame(Serialize(firstResults[second.Record.Id], rowFormat), Serialize(second, rowFormat)))
            .Select(second => second.Record.Id)
            .ToList();
    }

    private async Task<IEnumerable<ComputedRow>> ComputeSuccessfully(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) =>
        (await computer.Compute(records, cancellation)).Where(row => row.FinalWish is null);

    private static Wish? RefuseTwin(SourceRecord record) => record.Problem is { } problem ? new FailedRecord(record.Id, problem) : null;

    private Wish? RefuseLoss(SourceRecord record) =>
        mustCopyExactly && ExactCopy.FindLoss(record.Fields, JsonSerializer.SerializeToNode(record.Fields.Deserialize<TRow>(rowFormat), rowFormat)) is { } loss
            ? new FailedRecord(record.Id, $"the copy would not be exact: {loss}, because of the record {typeof(TRow).Name} in the script. Correct it there. Documents of an index can be copied without a record")
            : null;

    private Wish ToWantedRecord(ComputedRow row) => new WantedRecord(
        row.Record.Id,
        targets.ToDictionary(target => target.Name, target => Serialize(row, target.ValueFormat.SerializerOptions)),
        definition.Mode == WriteMode.UpdateExisting ? new Dictionary<string, JsonObject>() : targets.ToDictionary(target => target.Name, target => SerializeWholeRecord(row, target)));

    private JsonObject SerializeWholeRecord(ComputedRow row, IRecordTarget target)
    {
        var format = target.ValueFormat.SerializerOptions;
        if (definition.Targets.Count > 0) return Serialize(row, format);
        var changedRow = ApplyTo(row.Record.Fields, row).Deserialize<TRow>(rowFormat);
        return (JsonObject)JsonSerializer.SerializeToNode(changedRow, format)!;
    }

    private JsonObject ApplyTo(JsonObject recordFields, ComputedRow row)
    {
        var changed = (JsonObject)recordFields.DeepClone();
        foreach (var (name, value) in Serialize(row, rowFormat)) changed[name] = value?.DeepClone();
        return changed;
    }

    private static JsonObject Serialize(ComputedRow row, JsonSerializerOptions format)
    {
        var fields = row.Document is null ? new JsonObject() : (JsonObject)row.Document.DeepClone();
        foreach (var field in row.Fields) fields[format.FindName(field.Field.Property)] = JsonSerializer.SerializeToNode(field.Value, field.Field.Property.PropertyType, format);
        return fields;
    }
}
