using System.Reflection;
using Pbar6.Core.Databases.Targets;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables;

namespace Pbar6.Scripting.References.Tables;

public sealed record TableReference<TRow>(string Connection, string Table) : ISourceReference<TRow>, ILookupReferenceOf<TRow>, ITargetReference where TRow : class
{
    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var database = connections.Connect<SqlDatabase>(Connection);
        var mapping = TableMappingFactory.Create(typeof(TRow), Table, idProperty);
        var source = new SqlRecordSource(database, mapping);
        IRecordTarget ownTable = new SqlRecordTarget(Connection, database, mapping, source);
        return new ConnectedSource($"{Connection}/{Table}", source, new SqlValueFormat(database.Dialect).SerializerOptions, [ownTable]) { WritesTo = [Connection] };
    }

    IRecordTarget ITargetReference.Connect(PlatformConnections connections, ConnectedSource source)
    {
        var table = Connect(connections, source.IdProperty?.DeclaringType == typeof(TRow) ? source.IdProperty : null);
        return table.Name == source.Name ? source.DefaultTargets.Single() : new OtherTableTarget(table.Name, (SqlRecordTarget)table.DefaultTargets.Single());
    }

    public string FindDataSource(PlatformConnections connections) => Connection;

    public IRowLookup Connect(PlatformConnections connections)
    {
        var connected = Connect(connections, idProperty: null);
        return new SourceRowLookup(Table, typeof(TRow), connected.Records, connected.RowFormat);
    }
}
