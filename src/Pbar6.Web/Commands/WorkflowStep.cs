namespace Pbar6.Web.Commands;

public sealed record WorkflowStep(string Command, string Title, string About)
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Inputs { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    public bool IsSafe { get; init; }

    public bool IsPossibleInProduction { get; init; } = true;
}
