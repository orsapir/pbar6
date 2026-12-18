using System.Reflection;
using Pbar6.Scripting.Assembling;

namespace Pbar6.Scripting.References;

public interface ISourceReference<TRow> : IReaderReference<TRow> where TRow : class
{
    ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty);

    ConnectedReader IReaderReference<TRow>.ConnectReader(PlatformConnections connections)
    {
        var source = Connect(connections, null);
        return new ConnectedReader(source.Name, source.Records, source.RowFormat);
    }
}
