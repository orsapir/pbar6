using Pbar6.Scripting.Apis;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;

namespace Pbar6.Scripting.References.Apis;

public sealed record ApiCallReference<TAnswer>(string Connection, string Path) : ILookupReference where TAnswer : class
{
    public IRowLookup Connect(PlatformConnections connections) => new ApiLookup(connections.Connect<ApiClient>(Connection), Path, typeof(TAnswer));
}
