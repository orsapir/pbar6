using System.Linq.Expressions;
using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public sealed class ChainStart<TCommon>(ChainDefinition<TCommon> definition) where TCommon : class
{
    public ChainBuilder<TCommon> From<TRow>(IReaderReference<TRow> source, Func<TRow, TCommon> toCommon, Expression<Func<TRow, object?>>? date = null) where TRow : class =>
        new ChainBuilder<TCommon>(definition).Then(source, toCommon, date);
}
