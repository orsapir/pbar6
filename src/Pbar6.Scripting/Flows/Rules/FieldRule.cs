using System.Linq.Expressions;

namespace Pbar6.Scripting.Flows.Rules;

public sealed record FieldRule<TRow>(IReadOnlyList<RuleField> Fields, Func<TRow, IReadOnlyList<object>, IReadOnlyList<object?>> ComputeValues)
{
    public static FieldRule<TRow> ForProperty<TValue>(Expression<Func<TRow, TValue>> property, Func<TRow, IReadOnlyList<object>, object?> computeValue)
    {
        var selected = PropertySelector.Find(property);
        return new FieldRule<TRow>([new RuleField(selected)], (row, joined) => [computeValue(row, joined)]);
    }

    public static FieldRule<TRow> ForEveryPropertyOf<TResult>(Func<TRow, IReadOnlyList<object>, TResult> computeResult) where TResult : class
    {
        var properties = typeof(TResult).GetProperties();
        return new FieldRule<TRow>(
            properties.Select(property => new RuleField(property)).ToList(),
            (row, joined) =>
            {
                var result = computeResult(row, joined);
                return properties.Select(property => property.GetValue(result)).ToList();
            });
    }
}
