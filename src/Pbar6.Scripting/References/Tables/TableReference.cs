using System.Reflection;
using Pbar6.Core.Databases.Targets;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables;

namespace Pbar6.Scripting.References.Tables;

public sealed record TableReference<TRow>(string Connection, string Table) : ISourceReference<TRow>, ILookupReferenceOf<TRow> where TRow : class
{
    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var database = connections.Connect<SqlDatabase>(Connection);
        var mapping = TableMappingFactory.Create(typeof(TRow), Table, idProperty);
        var source = new SqlRecordSource(database, mapping);
        IRecordTarget ownTable = new SqlRecordTarget(Connection, database, mapping, source);
        return new ConnectedSource($"{Connection}/{Table}", source, new SqlValueFormat(database.Dialect).SerializerOptions, [ownTable]);
    }

    public IRowLookup Connect(PlatformConnections connections)
    {
        var connected = Connect(connections, null);
        return new SourceRowLookup(Table, typeof(TRow), connected.Records, connected.RowFormat);
    }
}
