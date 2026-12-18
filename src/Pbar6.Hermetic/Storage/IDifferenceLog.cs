using Pbar6.Hermetic.Checking;

namespace Pbar6.Hermetic.Storage;

public interface IDifferenceLog
{
    Task Record(string chain, IReadOnlyList<FoundDifference> found, CancellationToken cancellation);

    Task<IReadOnlyList<DifferenceGroup>> ReadOpenGroups(string chain, TimeSpan allowedDelay, CancellationToken cancellation);
}
