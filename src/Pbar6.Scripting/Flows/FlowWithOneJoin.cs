using System.Linq.Expressions;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;
using Pbar6.Scripting.References.Apis;

namespace Pbar6.Scripting.Flows;

public sealed class Flow<TRow, TFirst>(FlowDefinition<TRow> definition) : FlowBuilder<TRow, Flow<TRow, TFirst>>(definition)
    where TRow : class
    where TFirst : class
{
    public Flow<TRow, TFirst, TSecond> Join<TSecond>(ILookupReferenceOf<TSecond> table, Func<TRow, object?> key) where TSecond : class =>
        Join(table, (row, _) => key(row));

    public Flow<TRow, TFirst, TSecond> Join<TSecond>(ILookupReferenceOf<TSecond> table, Func<TRow, TFirst, object?> key) where TSecond : class
    {
        AddJoin(table, (row, joined) => JoinKey.FromValue(key(row, (TFirst)joined[0])));
        return new Flow<TRow, TFirst, TSecond>(Definition);
    }

    public Flow<TRow, TFirst, TSecond> Ask<TSecond>(ApiCallReference<TSecond> call, Func<TRow, object?> question) where TSecond : class =>
        Ask(call, (row, _) => question(row));

    public Flow<TRow, TFirst, TSecond> Ask<TSecond>(ApiCallReference<TSecond> call, Func<TRow, TFirst, object?> question) where TSecond : class
    {
        AddJoin(call, (row, joined) => JoinKey.FromQuestion(question(row, (TFirst)joined[0]), Definition.WrittenFields));
        return new Flow<TRow, TFirst, TSecond>(Definition);
    }

    public Flow<TRow, TFirst> Where(Func<TRow, TFirst, bool> isWanted) => AddFilter((row, joined) => isWanted(row, (TFirst)joined[0]));

    public Flow<TRow, TFirst> Set<TValue>(Expression<Func<TRow, TValue>> property, Func<TRow, TFirst, TValue> value) =>
        AddRule(FieldRule<TRow>.ForProperty(property, (row, joined) => value(row, (TFirst)joined[0])));

    public Flow<TRow, TFirst> Send<TResult>(ITargetReference topic, Func<TRow, TFirst, TResult> message) where TResult : class => Update(topic, message);

    public Flow<TRow, TFirst> Update<TResult>(ITargetReference target, Func<TRow, TFirst, TResult> fields) where TResult : class =>
        AddRule(target, FieldRule<TRow>.ForEveryPropertyOf((row, joined) => fields(row, (TFirst)joined[0])));
}
