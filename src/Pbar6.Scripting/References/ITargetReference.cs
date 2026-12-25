using Pbar6.Core.Databases.Targets;
using Pbar6.Scripting.Assembling;

namespace Pbar6.Scripting.References;

public interface ITargetReference
{
    IRecordTarget Connect(PlatformConnections connections, ConnectedSource source);

    string FindDataSource(PlatformConnections connections);
}
