using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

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

    public ReflowScript During(TimeWindow window) => Source switch
    {
        IDatedSource dated => this with { Source = dated.During(window) },
        _ when window.IsEverything => this,
        _ => throw new UserDecisionNeededException("The source of this script can't be limited to dates, so a run can't start. Use a source that knows dates, such as a table, an index, a file or stored messages."),
    };
}
