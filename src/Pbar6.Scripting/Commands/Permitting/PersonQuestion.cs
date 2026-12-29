namespace Pbar6.Scripting.Commands.Permitting;

public sealed record PersonQuestion(string Text, string Answer)
{
    private const string Sure = "YES";
    private const string Delete = "DELETE";

    public static IReadOnlyList<PersonQuestion> List(string place, bool changesProduction, bool mayDelete) =>
    [
        .. changesProduction ? [new("This is production. Type the name of the place", place), new($"Are you sure? What this changes in {place} can't be undone. Type {Sure}", Sure)] : Array.Empty<PersonQuestion>(),
        .. mayDelete ? [new($"This may delete records in {place} for good. Type {Delete}", Delete)] : Array.Empty<PersonQuestion>(),
    ];

    public bool IsAnsweredBy(string? text) => Answer.Equals(text?.Trim(), StringComparison.OrdinalIgnoreCase);
}
