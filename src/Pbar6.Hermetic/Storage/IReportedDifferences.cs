namespace Pbar6.Hermetic.Storage;

public interface IReportedDifferences
{
    Task<IReadOnlyDictionary<string, long>> Read(string chain, CancellationToken cancellation);

    Task Save(string chain, IReadOnlyDictionary<string, long> recordsByGroup, CancellationToken cancellation);
}
