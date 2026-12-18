using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Targets;

namespace Pbar6.Core.Scripts;

public sealed record ReflowScript(
    string Name,
    string Version,
    IRecordSource Source,
    IReadOnlyList<IRecordTarget> Targets,
    IRecordComputation Computation,
    WriteMode Mode,
    IReadOnlySet<string> FieldsWithNewFormat)
{
    public bool MayAddRecords => Mode != WriteMode.UpdateExisting;
}
