using System.Reflection;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Flows;
using Pbar6.Sql.Tables;

namespace Pbar6.Scripting.Assembling;

public sealed class ScriptAssembler(PlatformConnections connections, ScriptIdentity identity, SourceNames names)
{
    public AssembledScript Assemble<TRow>(FlowDefinition<TRow> definition) where TRow : class
    {
        var source = ChooseDateField(definition.Source.Connect(connections, definition.IdProperty), definition.DateProperty) with { IdProperty = definition.IdProperty };
        var targets = definition.Targets.Count == 0 ? source.DefaultTargets : definition.Targets.Select(target => target.Connect(connections, source)).ToList();
        var lookups = definition.Joins.Select(join => join.Reference.Connect(connections)).ToList();
        foreach (var dataSource in definition.Targets.Count == 0 ? source.WritesTo : definition.Targets.Select(target => target.FindDataSource(connections))) connections.EnsureMayWrite(dataSource);
        names.EnsureAllUsed();
        if (definition.WritesWholeDocuments) EnsureTakeWholeDocuments(targets);
        var fieldsWithNewFormat = targets.SelectMany(target => definition.FieldsWithNewFormat.Select(target.ValueFormat.SerializerOptions.PropertyNamingPolicy!.ConvertName)).ToHashSet();
        var computation = new TypedRecordComputation<TRow>(definition, lookups, targets, source.RowFormat);
        return new AssembledScript(new ReflowScript(identity.Name, identity.Version, source.Records, targets, computation, definition.Mode, fieldsWithNewFormat), DescribeUse(definition, source, lookups, targets));
    }

    private static void EnsureTakeWholeDocuments(IEnumerable<IRecordTarget> targets)
    {
        if (targets.FirstOrDefault(target => target is ISourceBoundTarget) is { } source) throw new UserDecisionNeededException($"The script reads {source.Name} and writes whole documents into it. Write only the fields that change, such as new {{ Country = ... }}.");
        if (targets.FirstOrDefault(target => target is OtherTableTarget) is { } table) throw new UserDecisionNeededException($"{table.Name} is a table, so the script must name its columns. Use a record for them instead of whole documents.");
    }

    private static ConnectedSource ChooseDateField(ConnectedSource source, PropertyInfo? property) => (property, source.Records) switch
    {
        (null, _) => source,
        ({ } date, IDatedSource dated) => source with { Records = dated.UseDateField(source.RowFormat.FindName(date)) },
        _ => throw new UserDecisionNeededException($"{source.Name} can't be limited to dates. Remove .DateField from the script."),
    };

    private static UsedData DescribeUse<TRow>(FlowDefinition<TRow> definition, ConnectedSource source, IEnumerable<IRowLookup> lookups, IReadOnlyList<IRecordTarget> targets) where TRow : class => new(
    [
        new DataUse(source.Name, definition.CopiesRows && targets.Any(target => target is OtherTableTarget) ? FieldUsage.Copies : FieldUsage.Reads, source.RowFormat.ListFields(typeof(TRow)), source.Records as IInspectableFields),
        .. lookups.Select(lookup => lookup.Use),
        .. targets.Select(target => new DataUse(target.Name, FieldUsage.Writes, ListWrittenFields(definition, target), target as IInspectableFields)),
    ]);

    private static List<UsedField> ListWrittenFields<TRow>(FlowDefinition<TRow> definition, IRecordTarget target) where TRow : class =>
        definition.WrittenFields.Select(field => RowFields.Describe(target.ValueFormat.SerializerOptions.FindName(field.Property), field.Property)).ToList();
}
