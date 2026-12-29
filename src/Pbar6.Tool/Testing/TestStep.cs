namespace Pbar6.Tool.Testing;

public sealed record TestStep(string Part, string Title, string Touches)
{
    private const string Looks = "only looks";
    private const string OwnTables = "writes only into the two tables of pbar";

    public static IReadOnlyList<TestStep> All { get; } =
    [
        new("A run", "Do the servers answer?", Looks),
        new("A run", "Are the two tables of pbar there?", Looks),
        new("A run", "Look at 3 made-up records, before and after", Looks),
        new("A run", "Play crashes and odd values in memory", Looks),
        new("A run", "A small run with 60 made-up records", OwnTables),
        new("A run", "The same run again. It must change nothing", OwnTables),
        new("A schedule", "Add one that starts every minute", OwnTables),
        new("A schedule", "See it start by itself, twice. Takes about 2 minutes", OwnTables),
        new("A schedule", "Pause it, so that nothing starts any more. Takes about 1 minute", OwnTables),
        new("OpenShift", "The small run again, as a job in OpenShift", "starts one job that ends by itself, and writes only into the two tables of pbar") { OnlyOnComputer = true },
        new("The end", "Put everything away that this test added", "deletes only that, and only after you said so"),
    ];

    public bool OnlyOnComputer { get; init; }

    public bool OnlyLooks => Touches == Looks;

    public override string ToString() => $"{Title} ({Touches})";
}
