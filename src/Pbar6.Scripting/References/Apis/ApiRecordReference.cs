using System.Text.Json.Serialization.Metadata;
using Pbar6.Scripting.Apis;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;

namespace Pbar6.Scripting.References.Apis;

public sealed record ApiRecordReference<TRow>(string Connection, string PathWithId) : ILookupReferenceOf<TRow>, IReaderReference<TRow> where TRow : class
{
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    public IRowLookup Connect(PlatformConnections connections) => new SourceRowLookup($"{Connection}{PathWithId}", typeof(TRow), ConnectReader(connections).Records, Format);

    public ConnectedReader ConnectReader(PlatformConnections connections) => new(Connection, new ApiRecordReader(connections.Connect<ApiClient>(Connection), PathWithId), Format);
}
