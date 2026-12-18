using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public sealed class ChainStart<TCommon>(ChainDefinition<TCommon> definition) where TCommon : class
{
    public ChainBuilder<TCommon> From<TRow>(IReaderReference<TRow> source, Func<TRow, TCommon> toCommon) where TRow : class
    {
        definition.Links.Add(LinkFactory.Create(source, toCommon));
        return new ChainBuilder<TCommon>(definition);
    }
}
