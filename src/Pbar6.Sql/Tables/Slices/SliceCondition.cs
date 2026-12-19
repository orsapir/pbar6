using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;
using Pbar6.Sql.Tables.Partitions;

namespace Pbar6.Sql.Tables.Slices;

public sealed class SliceCondition
{
    private readonly List<string> conditions;
    private readonly List<SqlArgument> arguments;

    public SliceCondition(TableMapping mapping, PartitionTime time, (IEnumerable<string> Conditions, IEnumerable<SqlArgument> Arguments) always, TimePosition? after, TimePosition? upTo)
    {
        (conditions, arguments) = ([.. always.Conditions], [.. always.Arguments]);
        if (after?.Minute == TimePosition.WithoutTime) Add($"{time.Column} is null");
        else
        {
            if (after is not null) Add($"{time.Column} >= :slice_from", ("slice_from", time.StartOf(after.Minute)));
            if (upTo?.Minute == TimePosition.WithoutTime && after is null) Add($"{time.Column} is not null");
            else if (upTo is not null && upTo.Minute != TimePosition.WithoutTime) Add($"{time.Column} < :slice_until", ("slice_until", time.StartOf(upTo.Id.Length == 0 ? upTo.Minute : upTo.Minute + 1)));
        }
        if (after is null || after.Minute != TimePosition.WithoutTime && (upTo is null || !IsInOneMinute(after, upTo))) return;
        if (after.Id.Length > 0) Add($"{mapping.IdColumn.Name} > :after_id", ("after_id", mapping.ToIdParameter(after.Id)));
        if (upTo?.Id.Length > 0) Add($"{mapping.IdColumn.Name} <= :up_to_id", ("up_to_id", mapping.ToIdParameter(upTo.Id)));
    }

    public string Where => conditions.Count == 0 ? "" : $" where {string.Join(" and ", conditions)}";

    public SqlArgument[] Arguments => [.. arguments];

    private static bool IsInOneMinute(TimePosition after, TimePosition upTo) => upTo.Minute == after.Minute || (upTo.Id.Length == 0 && upTo.Minute == after.Minute + 1);

    private void Add(string condition, params SqlArgument[] values)
    {
        conditions.Add(condition);
        arguments.AddRange(values);
    }
}
