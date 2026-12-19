using Pbar6.Web.Scripts;

namespace Pbar6.Web.Commands.Catalog;

public static class Workflows
{
    private static readonly WorkflowStep CompareFields = new("fields", "Compare the fields", "Does the script still fit the tables and indices here? This finds a schema that changed.") { IsSafe = true };

    public static IReadOnlyDictionary<ScriptKind, IReadOnlyList<WorkflowStep>> All { get; } = new Dictionary<ScriptKind, IReadOnlyList<WorkflowStep>>
    {
        [ScriptKind.Reflow] =
        [
            CompareFields,
            new("try", "Try a few records", "See five records before and after.") { IsSafe = true },
            new("rehearse", "Rehearse 2,000 records", "See what would change, and what would fail.") { IsSafe = true },
            new("simulate", "Simulate crashes", "A copy in memory, with dying workers and odd values. Not in production.") { IsSafe = true, IsPossibleInProduction = false },
            new("run", "Run the first 1,000", "A small real run. Production needs it before the whole run.") { Inputs = new Dictionary<string, IReadOnlyList<string>> { ["first"] = ["1000"] } },
            new("run", "Run all chosen dates", "Every record of the dates you choose. A second pass checks them again."),
        ],
        [ScriptKind.Check] =
        [
            CompareFields,
            new("check", "Compare once", "Compares all data sources, and puts equal differences into one group."),
            new("diffs", "Look at the differences", "Judge each group: is it harmless or bad?"),
        ],
        [ScriptKind.Store] =
        [
            CompareFields,
            new("capture", "Copy what is there now", "Copies every message that Kafka still has, and stops.") { Inputs = new Dictionary<string, IReadOnlyList<string>> { ["once"] = ["yes"] } },
            new("status", "Look at the store", "How many messages are stored, waiting or lost?"),
        ],
    };
}
