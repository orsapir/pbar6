using System.Reflection;
using Pbar6.Core.Databases.Targets;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Scripting.Assembling;

namespace Pbar6.Scripting.References.Indices;

public sealed record IndexReference(string Index, bool RefreshesFirst = false) : ITargetReference, ISourceReference<JsonObject>
{
    public IndexReference RefreshFirst() => this with { RefreshesFirst = true };

    public IRecordTarget Connect(PlatformConnections connections, ConnectedSource source)
    {
        if (source.DefaultTargets.FirstOrDefault(target => target is SourceIndexTarget && target.Name == Index) is { } sameIndex) return sameIndex;
        return new ElasticsearchTarget(Index, connections.ConnectIndex(Index), ElasticsearchValueFormat.Default);
    }

    public string FindDataSource(PlatformConnections connections) => connections.FindIndex(Index).DataSource;

    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty) => new TypedIndexReference<JsonObject>(Index, RefreshesFirst).Connect(connections, idProperty);
}
