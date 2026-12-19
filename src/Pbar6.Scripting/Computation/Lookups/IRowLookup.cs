using Pbar6.Core.Databases.Fields;

namespace Pbar6.Scripting.Computation.Lookups;

public interface IRowLookup
{
    int MostSampleRecords { get; }

    DataUse Use { get; }

    string DescribeMissing(string? key);

    Task<IReadOnlyDictionary<string, LookupResult>> Find(IReadOnlyCollection<string> keys, CancellationToken cancellation);
}
