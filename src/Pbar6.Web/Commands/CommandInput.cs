namespace Pbar6.Web.Commands;

public sealed record CommandInput(string Name, string Label, InputKind Kind)
{
    public bool IsWord { get; init; }

    public bool IsRequired { get; init; }

    public string? NotNeededWith { get; init; }

    public string? Hint { get; init; }

    public string? Suggestion { get; init; }

    public IReadOnlyList<string> Choices { get; init; } = [];

    public string? ChoicesFrom { get; init; }

    public bool IsRare { get; init; }

    public CommandEffect? Effect { get; init; }

    public string? Warning { get; init; }

    public string? Confirms { get; init; }
}
