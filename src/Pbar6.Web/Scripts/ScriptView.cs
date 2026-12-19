namespace Pbar6.Web.Scripts;

public sealed record ScriptView(string Name, ScriptKind Kind, string Description, string Owner, IReadOnlyList<string> Variants, bool HasDates, DateTime ChangedAt, string? Version);
