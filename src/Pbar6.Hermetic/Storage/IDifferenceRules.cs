namespace Pbar6.Hermetic.Storage;

public interface IDifferenceRules
{
    Task<IReadOnlyDictionary<string, DifferenceRule>> Read(string chain, CancellationToken cancellation);

    Task Propose(string chain, string group, string verdict, string reason, CancellationToken cancellation);

    Task Approve(string chain, string group, string approvedBy, CancellationToken cancellation);
}
