using System.Linq.Expressions;
using Pbar6.Hermetic.Commands;
using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public sealed class ChainBuilder<TCommon>(ChainDefinition<TCommon> definition) where TCommon : class
{
    public ChainDefinition<TCommon> Definition => definition;

    public ChainBuilder<TCommon> Then<TRow>(IReaderReference<TRow> source, Func<TRow, TCommon> toCommon, Expression<Func<TRow, object?>>? date = null) where TRow : class
    {
        definition.Links.Add(LinkFactory.Create(source, toCommon, date));
        return this;
    }

    public ChainBuilder<TCommon> Ignore(params string[] fields)
    {
        definition.IgnoredFields.UnionWith(fields);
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
