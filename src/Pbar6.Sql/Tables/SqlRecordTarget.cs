using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;
using Pbar6.Sql.Access;
using Pbar6.Sql.Access.Batching;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables;

public sealed class SqlRecordTarget(string name, SqlDatabase database, TableMapping mapping, SqlRecordSource tableReader) : ISourceBoundTarget, IInspectableFields
{
    private readonly TableStatementBuilder statements = new(mapping, database.Dialect);

    public string Name => name;

    public ITargetValueFormat ValueFormat { get; } = new SqlValueFormat(database.Dialect);

    public async Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) =>
        (await tableReader.ReadByIds(ids, cancellation)).ToDictionary(record => record.Id, record => record.AsStored());

    public Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation) => database.Change<IReadOnlyList<WriteReply>>(async session =>
    {
        var replies = new List<WriteReply>(changes.Count);
        var time = tableReader.Partitions.Known;
        foreach (var group in changes.Select(change => (Change: change, Statement: statements.Build(change, time))).GroupBy(entry => entry.Statement.Sql))
        {
            var entries = group.ToList();
            var outcomes = await session.ExecuteRows(group.Key, entries.Select(entry => entry.Statement.Arguments).ToList());
            replies.AddRange(entries.Zip(outcomes, (entry, outcome) => ToReply(entry.Change, outcome)));
        }
        return replies;
    }, cancellation);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) =>
        new TableFieldInspector(database, mapping.Table).InspectFields(usage, fields, cancellation);

    private WriteReply ToReply(RecordChange change, RowOutcome outcome)
    {
        if (outcome.Problem is null) return new WriteReply(change.Id, outcome.AffectedRows == 1 ? WriteOutcome.Written : WriteOutcome.ChangedBySomeoneElse);
        return change.Kind == ChangeKind.Add && database.Dialect.IsUniqueViolation(outcome.Problem)
            ? new WriteReply(change.Id, WriteOutcome.ChangedBySomeoneElse)
            : new WriteReply(change.Id, WriteOutcome.Refused, outcome.Problem.Message);
    }
}
