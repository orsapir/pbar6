using Pbar6.Scripting.Flows;
using Pbar6.Scripting.References;
using Pbar6.Scripting.References.Tables;

namespace Pbar6.Scripting;

public static class Reflow
{
    public static Flow<TRow> From<TRow>(ISourceReference<TRow> source) where TRow : class => new(new FlowDefinition<TRow>(source));

    public static Flow<TRow> Table<TRow>(string dataset) where TRow : class => From(new DatasetReference<TRow>(dataset));
}
