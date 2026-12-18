namespace Pbar6.Hermetic.Storage;

public interface IDifferenceRules
{
    Task Propose(string chain, DifferenceGroup group, string verdict, string reason, CancellationToken cancellation);

    Task Approve(string chain, DifferenceGroup group, string approvedBy, CancellationToken cancellation);
}
