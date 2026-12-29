using Pbar6.Core.Databases.Targets;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.References;

namespace Pbar6.MadeUp;

public sealed record NotesReference : ITargetReference
{
    public IRecordTarget Connect(PlatformConnections connections, ConnectedSource source) => new NotesTarget(connections.ConnectTaskStorage());

    public string FindDataSource(PlatformConnections connections) => connections.TaskStorage;
}
