using Pbar6.Scripting.Assembling;

namespace Pbar6.Scripting.References;

public interface IReaderReference<TRow> where TRow : class
{
    ConnectedReader ConnectReader(PlatformConnections connections);
}
