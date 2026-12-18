using Pbar6.Core.Scripts;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Flows;

namespace Pbar6.Scripting.Assembling;

public sealed class ScriptAssembler(PlatformConnections connections, ScriptIdentity identity, SourceNames names)
{
    public AssembledScript Assemble<TRow>(FlowDefinition<TRow> definition) where TRow : class
    {
        var source = definition.Source.Connect(connections, definition.IdProperty);
        var targets = definition.Targets.Count == 0 ? source.DefaultTargets : definition.Targets.Select(target => target.Connect(connections, source)).ToList();
        var lookups = definition.Joins.Select(join => join.Reference.Connect(connections)).ToList();
        names.EnsureAllUsed();
        var fieldsWithNewFormat = targets.SelectMany(target => definition.FieldsWithNewFormat.Select(target.ValueFormat.SerializerOptions.PropertyNamingPolicy!.ConvertName)).ToHashSet();
        var computation = new TypedRecordComputation<TRow>(definition, lookups, targets, source.RowFormat);
        return new AssembledScript(new ReflowScript(identity.Name, identity.Version, source.Records, targets, computation, definition.Mode, fieldsWithNewFormat));
    }
}
