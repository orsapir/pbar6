using System.Reflection;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.References.Indices;

namespace Pbar6.Scripting.References.Tables;

public sealed record DatasetReference<TRow>(string Dataset) : ISourceReference<TRow> where TRow : class
{
    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var settings = connections.FindDataset(Dataset);
        var table = new TableReference<TRow>(settings.DataSource, settings.Table).Connect(connections, idProperty);
        return settings.Index is null ? table : table with { DefaultTargets = [new IndexReference(settings.Index).Connect(connections, table), .. table.DefaultTargets], WritesTo = [connections.FindIndex(settings.Index).DataSource, .. table.WritesTo] };
    }
}
