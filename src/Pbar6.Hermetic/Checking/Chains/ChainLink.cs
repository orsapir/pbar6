using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Hermetic.Checking.Chains;

public sealed record ChainLink(string Name, IRecordReader Records, Func<SourceRecord, JsonObject> ToCommon, DataUse? Use = null)
{
    public IRecordSource? Listable => Records as IRecordSource;

    public ChainLink During(TimeWindow window) => Records switch
    {
        _ when window.IsEverything || Listable is null => this,
        IDatedSource dated => this with { Records = dated.During(window) },
        _ => throw new UserDecisionNeededException($"{Name} can't be limited to dates, so this check always compares everything."),
    };

    public ChainLink Without(IReadOnlySet<string> fields) => fields.Count == 0 ? this : this with { ToCommon = record => LeaveOut(ToCommon(record), fields) };

    private static JsonObject LeaveOut(JsonObject common, IReadOnlySet<string> fields)
    {
        foreach (var name in common.Select(field => field.Key).Where(name => fields.Any(field => name == field || name.StartsWith(field + ".", StringComparison.Ordinal))).ToList()) common.Remove(name);
        return common;
    }
}
