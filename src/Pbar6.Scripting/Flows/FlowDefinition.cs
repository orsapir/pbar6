using System.Reflection;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;

namespace Pbar6.Scripting.Flows;

public sealed class FlowDefinition<TRow>(ISourceReference<TRow> source) where TRow : class
{
    public ISourceReference<TRow> Source => source;
    public List<ITargetReference> Targets { get; } = [];
    public PropertyInfo? IdProperty { get; set; }
    public PropertyInfo? DateProperty { get; set; }
    public Func<TRow, bool> IsWanted { get; set; } = _ => true;
    public List<JoinDefinition<TRow>> Joins { get; } = [];
    public List<JoinedFilter<TRow>> JoinedFilters { get; } = [];
    public List<FieldRule<TRow>> Rules { get; } = [];
    public WriteMode Mode { get; set; } = WriteMode.UpdateExisting;
    public HashSet<string> FieldsWithNewFormat { get; } = [];

    public IEnumerable<RuleField> WrittenFields => Rules.SelectMany(rule => rule.Fields);

    public bool WritesWholeDocuments => Rules.Any(rule => rule.ComputeDocument is not null);

    public bool CopiesRows => Mode != WriteMode.UpdateExisting && Rules.Any(rule => rule.CopiesRow);
}
