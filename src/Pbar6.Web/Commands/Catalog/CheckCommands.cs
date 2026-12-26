using Pbar6.Scripting.Commands.Choosing.Dates;

namespace Pbar6.Web.Commands.Catalog;

public static class CheckCommands
{
    private static readonly CommandInput Everything = new(CheckDates.EverythingOption, "Compare every record there is, without dates", InputKind.Switch);
    private static readonly IReadOnlyList<CommandInput> ChosenDates = [CommonInputs.From with { IsRequired = true, NotNeededWith = Everything.Name }, CommonInputs.Until with { IsRequired = true, NotNeededWith = Everything.Name }, Everything, CommonInputs.AcceptSize];
    private static readonly CommandInput LastHours = new(CheckDates.LastHoursOption, "How many hours, counted back from each comparison", InputKind.Number) { IsRequired = true, NotNeededWith = Everything.Name, Suggestion = "24" };

    public static IReadOnlyList<CommandForm> All { get; } =
    [
        new("check", "Compare once", "Compares all data sources and puts equal differences into one group. When records differ, it waits the allowed delay and looks at them again.", CommandEffect.OwnTables, [.. ChosenDates, CommonInputs.OtherSources]),
        new("watch", "Keep comparing", "Compares again and again, until you stop it.", CommandEffect.OwnTables, [new("minutes", "Minutes between comparisons", InputKind.Number) { Suggestion = "5" }, LastHours, Everything, CommonInputs.AcceptSize, CommonInputs.OtherSources]) { KeepsWorking = true },
        new("diffs", "Show differences", "Compares now and shows the groups of differences. When the script saves them, it shows the last comparison.", CommandEffect.Nothing, [.. ChosenDates, new("json", "As JSON, for programs", InputKind.Switch)]),
        new("trace", "Trace a record", "Shows one record in every data source.", CommandEffect.Nothing, [new("id", "Record ID", InputKind.Text) { IsRequired = true }]),
        new("propose", "Propose a verdict", "Saves a verdict about a group, for a person to approve.", CommandEffect.OwnTables,
        [
            CommonInputs.Group,
            new("verdict", "Verdict", InputKind.Choice) { IsRequired = true, Choices = ["harmless", "bad", "unsure"] },
            new("reason", "Reason", InputKind.Text) { IsRequired = true },
        ]),
        new("approve", "Approve a verdict", "Turns the proposed verdict of a group into a rule.", CommandEffect.OwnTables, [CommonInputs.Group, CommonInputs.By]),
        CommonInputs.Fields,
    ];
}
