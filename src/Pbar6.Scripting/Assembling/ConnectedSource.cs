using System.Reflection;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Targets;

namespace Pbar6.Scripting.Assembling;

public sealed record ConnectedSource(string Name, IRecordSource Records, JsonSerializerOptions RowFormat, IReadOnlyList<IRecordTarget> DefaultTargets)
{
    public PropertyInfo? IdProperty { get; init; }

    public IReadOnlyList<string> WritesTo { get; init; } = [];
}
