using Pbar6.Hermetic.Commands;
using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public sealed class ChainBuilder<TCommon>(ChainDefinition<TCommon> definition) where TCommon : class
{
    public ChainDefinition<TCommon> Definition => definition;

    public ChainBuilder<TCommon> Then<TRow>(IReaderReference<TRow> source, Func<TRow, TCommon> toCommon) where TRow : class
    {
        definition.Links.Add(LinkFactory.Create(source, toCommon));
        return this;
    }

    public ChainBuilder<TCommon> AllowDelay(TimeSpan delay)
    {
        definition.AllowedDelay = delay;
        return this;
    }

    public ChainBuilder<TCommon> SaveDifferences()
    {
        definition.SavesDifferences = true;
        return this;
    }

    public Task<int> Run(string[] arguments) => HermeticCommandLine.Run(definition, arguments);
}
