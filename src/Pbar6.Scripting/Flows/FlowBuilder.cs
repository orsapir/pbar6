using System.Linq.Expressions;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;

namespace Pbar6.Scripting.Flows;

public abstract class FlowBuilder<TRow, TSelf>(FlowDefinition<TRow> definition)
    where TRow : class
    where TSelf : FlowBuilder<TRow, TSelf>
{
    public FlowDefinition<TRow> Definition => definition;

    public TSelf Id(Expression<Func<TRow, object>> property) => Change(() => definition.IdProperty = PropertySelector.Find(property));

    public TSelf DateField(Expression<Func<TRow, object?>> property) => Change(() => definition.DateProperty = PropertySelector.Find(property));

    public TSelf Where(Func<TRow, bool> isWanted) => Change(() =>
    {
        var isWantedSoFar = definition.IsWanted;
        definition.IsWanted = row => isWantedSoFar(row) && isWanted(row);
    });

    public TSelf Upsert() => Change(() => definition.Mode = WriteMode.Upsert);

    public TSelf InsertMissing() => Change(() => definition.Mode = WriteMode.InsertMissing);

    public TSelf AllowNewFormat(params string[] fields) => Change(() => definition.FieldsWithNewFormat.UnionWith(fields));

    public Task<int> Run(string[] arguments) => CommandLine.Run(definition, arguments);

    protected TSelf AddFilter(Func<TRow, IReadOnlyList<object>, bool> isWanted) => Change(() => definition.JoinedFilters.Add(new JoinedFilter<TRow>(definition.Joins.Count, isWanted)));

    protected TSelf AddRule(FieldRule<TRow> rule) => Change(() => definition.Rules.Add(rule));

    protected TSelf AddRule(ITargetReference target, FieldRule<TRow> rule) => Change(() =>
    {
        definition.Targets.Add(target);
        definition.Rules.Add(rule);
    });

    protected void AddJoin(ILookupReference reference, Func<TRow, IReadOnlyList<object>, string?> findKey) => definition.Joins.Add(new JoinDefinition<TRow>(reference, findKey));

    private TSelf Change(Action change)
    {
        change();
        return (TSelf)this;
    }
}
