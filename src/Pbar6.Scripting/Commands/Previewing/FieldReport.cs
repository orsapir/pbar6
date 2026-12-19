using Pbar6.Core.Databases.Fields.Inspecting;

namespace Pbar6.Scripting.Commands.Previewing;

public sealed record FieldReport(string Usage, string Place, IReadOnlyList<string> Fields, bool WasCompared, IReadOnlyList<string> Wrong, IReadOnlyList<string> WorthALook)
{
    public static FieldReport Describe(InspectedUse inspected) => new(
        inspected.Use.Usage.ToString().ToLowerInvariant(),
        inspected.Use.Place,
        inspected.Use.Fields.Select(field => field.Name).ToList(),
        inspected.WasInspected,
        ListConcerns(inspected, concern => concern >= Concern.ProbablyWrong),
        ListConcerns(inspected, concern => concern == Concern.WorthALook));

    public IEnumerable<string> ToLines() =>
    [
        $"  {Usage,-7} {Place,-24} {(Fields.Count == 0 ? "whole records" : string.Join(", ", Fields))}{(WasCompared ? "" : " (not compared)")}",
        .. Wrong.Select(problem => $"    WRONG {problem}"),
        .. WorthALook.Select(remark => $"    LOOK  {remark}"),
    ];

    private static List<string> ListConcerns(InspectedUse inspected, Func<Concern, bool> isWanted) =>
        inspected.Concerns.Where(concern => isWanted(concern.Concern)).GroupBy(concern => concern.Explanation).Select(group => $"{string.Join(", ", group.Select(concern => concern.Field))}: {group.Key}").ToList();
}
