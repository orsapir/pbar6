namespace Pbar6.Scripting.Flows.Rules;

public sealed record JoinedFilter<TRow>(int JoinCount, Func<TRow, IReadOnlyList<object>, bool> IsWanted);
