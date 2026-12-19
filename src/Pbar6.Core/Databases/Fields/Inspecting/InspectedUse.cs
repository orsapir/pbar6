namespace Pbar6.Core.Databases.Fields.Inspecting;

public sealed record InspectedUse(DataUse Use, bool WasInspected, IReadOnlyList<FieldConcern> Concerns)
{
    public bool IsProbablyWrong => Concerns.Any(concern => concern.Concern >= Concern.ProbablyWrong);
}
