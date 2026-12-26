using Pbar6.Core.Histories;

namespace Pbar6.Web.Commands.Catalog;

public static class ReflowCommands
{
    public static IReadOnlyList<CommandForm> All { get; } =
    [
        new("try", "Try", "Shows some records before and after.", CommandEffect.Nothing,
        [
            new("records", "Number of records", InputKind.Number) { Suggestion = "5" },
            CommonInputs.From, CommonInputs.Until,
            new("id", "Only these record IDs", InputKind.List) { Hint = "One per line" },
            new("failed", "Only the records that need a decision", InputKind.Switch),
            CommonInputs.OtherSources,
        ]),
        new("rehearse", "Rehearse", "Computes records from everywhere in the source, and counts what would change.", CommandEffect.Nothing, [new("records", "Number of records", InputKind.Number) { Suggestion = "2000" }, CommonInputs.From, CommonInputs.Until, CommonInputs.AcceptSize, CommonInputs.OtherSources]),
        new("simulate", "Simulate", "Plays crashes, live changes and odd values on a copy in memory. Not possible in production.", CommandEffect.Nothing, [new("records", "Number of records", InputKind.Number) { Suggestion = "300" }, CommonInputs.From, CommonInputs.Until, CommonInputs.AcceptSize, CommonInputs.OtherSources]),
        new("run", "Run", "Starts a run on the dates you choose.", CommandEffect.YourData,
        [
            new("full", "First try, rehearse and do a small run. Stop when one of them finds a problem", InputKind.Switch),
            new("first", "Only the first records", InputKind.Number) { Hint = "A small run, such as 1000. Production needs one before the whole run" },
            CommonInputs.From with { IsRequired = true, NotNeededWith = CommonInputs.RunName.Name }, CommonInputs.Until with { IsRequired = true, NotNeededWith = CommonInputs.RunName.Name },
            new("name", "Name of the run", InputKind.Text) { IsRare = true, Hint = "Leave it empty for a name with the time" },
            new("new", "Start a new run, although the last one was stopped", InputKind.Switch) { IsRare = true },
            new(OldValueCost.KeepOption, "Keep the old values, so that this run can be undone", InputKind.Switch) { IsRare = true, Warning = "This is expensive. Before each change, pbar6 saves one more row for that record. For a billion records that can be more than 300 GB for each table or index, and the run takes longer." },
            new(OldValueCost.AcceptOption, "I know that this is expensive, and I need undo", InputKind.Switch) { Confirms = OldValueCost.KeepOption },
            CommonInputs.AcceptSize,
            new("without-small-run", "Skip the small run that production needs", InputKind.Switch) { IsRare = true },
            CommonInputs.OtherSources,
        ]),
        new("status", "Show status", "Shows the progress and the open records of a run.", CommandEffect.Nothing, [CommonInputs.RunName]),
        new("stop", "Stop", "Stops the run in all pods. It can continue later at the same place.", CommandEffect.OwnTables, [CommonInputs.RunName, CommonInputs.By with { IsRequired = false }]),
        new("continue", "Continue", "Goes on with a stopped run at the same place.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        new("retry", "Retry open records", "Does the records again that need a decision.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        new("accept", "Accept open records", "Leaves the open records as they are, with your name and reason.", CommandEffect.OwnTables, [CommonInputs.By, new("reason", "Reason", InputKind.Text) { IsRequired = true }, CommonInputs.RunName]),
        new("update", "Continue with the new script", "Stops all pods, gives the run the script as it is now, and goes on.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        new("undo", "Undo", "Puts the values from before the run back. Only for a run that kept its old values. Values that somebody changed after the run stay.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        new("forget", "Delete old values", "Deletes the saved old values of a run. It can't be undone after that.", CommandEffect.OwnTables, [CommonInputs.RunName with { IsRequired = true, Hint = null }]) { CantBeUndone = true },
        CommonInputs.Fields,
    ];
}
