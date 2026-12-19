using Pbar6.Core.Databases.Fields;

namespace Pbar6.Core.Scripts;

public sealed record AssembledScript(ReflowScript Script, UsedData Data)
{
    public AssembledScript(ReflowScript script) : this(script, new UsedData([]))
    {
    }
}
