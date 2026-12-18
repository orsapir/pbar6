using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;

namespace Pbar6.Scripting.References;

public interface ILookupReference
{
    IRowLookup Connect(PlatformConnections connections);
}
