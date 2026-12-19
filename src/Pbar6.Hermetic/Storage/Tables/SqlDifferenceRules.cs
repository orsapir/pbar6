using Pbar6.Core.Problems;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlDifferenceRules(SqlDatabase database) : IDifferenceRules
{
    public Task<IReadOnlyDictionary<string, DifferenceRule>> Read(string chain, CancellationToken cancellation) => database.Query(session => Read(session, chain), cancellation);

    public Task Propose(string chain, string group, string verdict, string reason, CancellationToken cancellation) => database.Change(session =>
        OpenShelf(session, chain).Replace([new MemoryRow(group, reason, verdict)]), cancellation);

    public Task Approve(string chain, string group, string approvedBy, CancellationToken cancellation) => database.Change(async session =>
    {
        var proposed = await OpenShelf(session, chain).Find(group) ?? throw new UserDecisionNeededException($"Nobody has proposed a verdict for group {group} yet.");
        await OpenShelf(session, chain).Replace([proposed with { Remark = approvedBy }]);
    }, cancellation);

    public static async Task<IReadOnlyDictionary<string, DifferenceRule>> Read(SqlSession session, string chain) =>
        (await OpenShelf(session, chain).ReadAll()).ToDictionary(row => row.Item, row => new DifferenceRule(row.State!, row.Body!, row.Remark));

    private static MemoryShelf OpenShelf(SqlSession session, string chain) => new(session, "difference-rule", chain);
}
