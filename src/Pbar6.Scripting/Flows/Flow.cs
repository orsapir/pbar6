using System.Linq.Expressions;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;
using Pbar6.Scripting.References.Apis;

namespace Pbar6.Scripting.Flows;

public sealed class Flow<TRow>(FlowDefinition<TRow> definition) : FlowBuilder<TRow, Flow<TRow>>(definition) where TRow : class
{
    public Flow<TRow, TFirst> Join<TFirst>(ILookupReferenceOf<TFirst> table, Func<TRow, object?> key) where TFirst : class
    {
        AddJoin(table, (row, _) => JoinKey.FromValue(key(row)));
        return new Flow<TRow, TFirst>(Definition);
    }

    public Flow<TRow, TFirst> Ask<TFirst>(ApiCallReference<TFirst> call, Func<TRow, object?> question) where TFirst : class
    {
        AddJoin(call, (row, _) => JoinKey.FromQuestion(question(row), Definition.WrittenFields));
        return new Flow<TRow, TFirst>(Definition);
    }

    public Flow<TRow> Set<TValue>(Expression<Func<TRow, TValue>> property, Func<TRow, TValue> value) =>
        AddRule(FieldRule<TRow>.ForProperty(property, (row, _) => value(row)));

    public Flow<TRow> Send<TResult>(ITargetReference topic, Func<TRow, TResult> message) where TResult : class => Update(topic, message);

    public Flow<TRow> Update<TResult>(ITargetReference target, Func<TRow, TResult> fields) where TResult : class =>
        AddRule(target, FieldRule<TRow>.ForEveryPropertyOf((row, _) => fields(row)));
}
