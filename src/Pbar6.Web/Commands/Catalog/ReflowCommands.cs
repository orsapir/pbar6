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
            CommonInputs.AcceptSize,
            new("without-small-run", "Skip the small run that production needs", InputKind.Switch) { IsRare = true },
            CommonInputs.MayDelete,
            CommonInputs.OtherSources,
        ]),
        new("status", "Show status", "Shows the progress and the open records of a run.", CommandEffect.Nothing, [CommonInputs.RunName]),
        new("stop", "Stop", "Stops the run in all pods. It can continue later at the same place.", CommandEffect.OwnTables, [CommonInputs.RunName, CommonInputs.By with { IsRequired = false }]),
        new("continue", "Continue", "Goes on with a stopped run at the same place.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        new("retry", "Retry open records", "Does the records again that need a decision.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.MayDelete, CommonInputs.OtherSources]),
        new("accept", "Accept open records", "Leaves the open records as they are, with your name and reason.", CommandEffect.OwnTables, [CommonInputs.By, new("reason", "Reason", InputKind.Text) { IsRequired = true }, CommonInputs.RunName]) { NeedsPerson = true },
        new("update", "Continue with the new script", "Stops all pods, gives the run the script as it is now, and goes on.", CommandEffect.YourData, [CommonInputs.RunName, CommonInputs.OtherSources]),
        CommonInputs.Fields,
    ];
}
