using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Hermetic.Checking.Chains;

public sealed record ChainLink(string Name, IRecordReader Records, Func<SourceRecord, JsonObject> ToCommon)
{
    public IRecordSource? Listable => Records as IRecordSource;
}
