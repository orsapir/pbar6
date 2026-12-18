using System.Reflection;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.References;

namespace Pbar6.Files;

public sealed record FileReference<TRow>(string Folder, string File) : ISourceReference<TRow>, ILookupReferenceOf<TRow> where TRow : class
{
    private static readonly JsonSerializerOptions Format = ElasticsearchValueFormat.Default.SerializerOptions;

    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var id = idProperty ?? typeof(TRow).GetProperty("Id") ?? typeof(TRow).GetProperty($"{typeof(TRow).Name}Id")
            ?? throw new UserDecisionNeededException($"{typeof(TRow).Name} has no property Id or {typeof(TRow).Name}Id. Name the ID with .Id(row => row.SomeProperty).");
        return new ConnectedSource($"{Folder}/{File}", new FileRecordSource(connections.Connect<FileFolder>(Folder), File, Format.FindName(id)), Format, []);
    }

    public IRowLookup Connect(PlatformConnections connections) => new SourceRowLookup(File, typeof(TRow), Connect(connections, null).Records, Format);
}
