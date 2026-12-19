namespace Pbar6.Hermetic.Storage.InProcess;

public sealed class ReportedByThisProcess : IReportedDifferences
{
    private IReadOnlyDictionary<string, long> reported = new Dictionary<string, long>();

    public Task<IReadOnlyDictionary<string, long>> Read(string chain, CancellationToken cancellation) => Task.FromResult(reported);

    public Task Save(string chain, IReadOnlyDictionary<string, long> recordsByGroup, CancellationToken cancellation)
    {
        reported = recordsByGroup;
        return Task.CompletedTask;
    }
}
