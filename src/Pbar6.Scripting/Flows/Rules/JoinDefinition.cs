using Pbar6.Scripting.References;

namespace Pbar6.Scripting.Flows.Rules;

public sealed record JoinDefinition<TRow>(ILookupReference Reference, Func<TRow, IReadOnlyList<object>, string?> FindKey);
