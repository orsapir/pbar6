using System.Linq.Expressions;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;
using Pbar6.Scripting.References.Apis;

namespace Pbar6.Scripting.Flows;

public sealed class Flow<TRow, TFirst, TSecond>(FlowDefinition<TRow> definition) : FlowBuilder<TRow, Flow<TRow, TFirst, TSecond>>(definition)
    where TRow : class
    where TFirst : class
    where TSecond : class
{
    public Flow<TRow, TFirst, TSecond, TThird> Join<TThird>(ILookupReferenceOf<TThird> table, Func<TRow, object?> key) where TThird : class =>
        Join(table, (row, _, _) => key(row));

    public Flow<TRow, TFirst, TSecond, TThird> Join<TThird>(ILookupReferenceOf<TThird> table, Func<TRow, TFirst, TSecond, object?> key) where TThird : class
    {
        AddJoin(table, (row, joined) => JoinKey.FromValue(key(row, (TFirst)joined[0], (TSecond)joined[1])));
        return new Flow<TRow, TFirst, TSecond, TThird>(Definition);
    }

    public Flow<TRow, TFirst, TSecond, TThird> Ask<TThird>(ApiCallReference<TThird> call, Func<TRow, TFirst, TSecond, object?> question) where TThird : class
    {
        AddJoin(call, (row, joined) => JoinKey.FromQuestion(question(row, (TFirst)joined[0], (TSecond)joined[1]), Definition.WrittenFields));
        return new Flow<TRow, TFirst, TSecond, TThird>(Definition);
    }

    public Flow<TRow, TFirst, TSecond> Where(Func<TRow, TFirst, TSecond, bool> isWanted) => AddFilter((row, joined) => isWanted(row, (TFirst)joined[0], (TSecond)joined[1]));

    public Flow<TRow, TFirst, TSecond> Set<TValue>(Expression<Func<TRow, TValue>> property, Func<TRow, TFirst, TSecond, TValue> value) =>
        AddRule(FieldRule<TRow>.ForProperty(property, (row, joined) => value(row, (TFirst)joined[0], (TSecond)joined[1])));

    public Flow<TRow, TFirst, TSecond> Send<TResult>(ITargetReference topic, Func<TRow, TFirst, TSecond, TResult> message) where TResult : class => Update(topic, message);

    public Flow<TRow, TFirst, TSecond> Update<TResult>(ITargetReference target, Func<TRow, TFirst, TSecond, TResult> fields) where TResult : class =>
        AddRule(target, FieldRule<TRow>.ForEveryPropertyOf((row, joined) => fields(row, (TFirst)joined[0], (TSecond)joined[1])));
}
