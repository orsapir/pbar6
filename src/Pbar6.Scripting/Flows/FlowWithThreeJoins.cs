using System.Linq.Expressions;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;

namespace Pbar6.Scripting.Flows;

public sealed class Flow<TRow, TFirst, TSecond, TThird>(FlowDefinition<TRow> definition) : FlowBuilder<TRow, Flow<TRow, TFirst, TSecond, TThird>>(definition)
    where TRow : class
    where TFirst : class
    where TSecond : class
    where TThird : class
{
    public Flow<TRow, TFirst, TSecond, TThird> Where(Func<TRow, TFirst, TSecond, TThird, bool> isWanted) => AddFilter((row, joined) => isWanted(row, (TFirst)joined[0], (TSecond)joined[1], (TThird)joined[2]));

    public Flow<TRow, TFirst, TSecond, TThird> Set<TValue>(Expression<Func<TRow, TValue>> property, Func<TRow, TFirst, TSecond, TThird, TValue> value) =>
        AddRule(FieldRule<TRow>.ForProperty(property, (row, joined) => value(row, (TFirst)joined[0], (TSecond)joined[1], (TThird)joined[2])));

    public Flow<TRow, TFirst, TSecond, TThird> Send<TResult>(ITargetReference topic, Func<TRow, TFirst, TSecond, TThird, TResult> message) where TResult : class => Update(topic, message);

    public Flow<TRow, TFirst, TSecond, TThird> Update<TResult>(ITargetReference target, Func<TRow, TFirst, TSecond, TThird, TResult> fields) where TResult : class =>
        AddRule(target, FieldRule<TRow>.ForEveryPropertyOf((row, joined) => fields(row, (TFirst)joined[0], (TSecond)joined[1], (TThird)joined[2])));
}
