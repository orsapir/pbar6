using Pbar6.Core.Problems;
using Pbar6.Sql.Access;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlDifferenceRules(SqlDatabase database) : IDifferenceRules
{
    private const string ThisRule = "CHAIN = :chain and STEP = :step and FIELD = :field and PATTERN = :pattern";

    public Task Propose(string chain, DifferenceGroup group, string verdict, string reason, CancellationToken cancellation) => database.Change(async session =>
    {
        await session.Execute($"delete from PBAR6_DIFFERENCE_RULE where {ThisRule}", Describe(chain, group));
        await session.Execute("insert into PBAR6_DIFFERENCE_RULE (CHAIN, STEP, FIELD, PATTERN, VERDICT, REASON) values (:chain, :step, :field, :pattern, :verdict, :reason)",
            [.. Describe(chain, group), ("verdict", verdict), ("reason", reason)]);
    }, cancellation);

    public Task Approve(string chain, DifferenceGroup group, string approvedBy, CancellationToken cancellation) => database.Change(async session =>
    {
        var approved = await session.Execute($"update PBAR6_DIFFERENCE_RULE set APPROVED_BY = :approved_by where {ThisRule}", [("approved_by", approvedBy), .. Describe(chain, group)]);
        if (approved == 0) throw new UserDecisionNeededException($"Nobody has proposed a verdict for group {group.Id} yet.");
    }, cancellation);

    private static SqlArgument[] Describe(string chain, DifferenceGroup group) => [("chain", chain), ("step", group.Step), ("field", group.Field), ("pattern", group.Pattern)];
}
