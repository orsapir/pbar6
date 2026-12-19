namespace Pbar6.Web.Scripts.Drafts;

public sealed record Draft(string Name, IReadOnlyList<DraftFile> Files);
