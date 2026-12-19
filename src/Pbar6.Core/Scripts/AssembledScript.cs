using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Scripts;

public sealed record AssembledScript(ReflowScript Script, UsedData Data)
{
    public AssembledScript(ReflowScript script) : this(script, new UsedData([]))
    {
    }

    public AssembledScript During(TimeWindow window) => this with { Script = Script.During(window) };
}
