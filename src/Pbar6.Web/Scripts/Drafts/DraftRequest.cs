namespace Pbar6.Web.Scripts.Drafts;

public sealed record DraftRequest(string Place, IReadOnlyDictionary<string, IReadOnlyList<string>> Inputs);
