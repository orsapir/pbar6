using Pbar6.Core.Execution.Safety;

namespace Pbar6.Web.Commands.Catalog;

public static class ToolCommands
{
    public static IReadOnlyList<CommandForm> All { get; } =
    [
        new("sources", "Test the data sources", "Connects to every data source and shows its version.", CommandEffect.Nothing, [new("types", "Only list the types that can be used", InputKind.Switch)]),
        new("check", "Check everything", "Checks the settings of every place, builds every script, and compares the fields with this place.", CommandEffect.Nothing, []),
        new("init", "Set up pbar6's own tables", "Shows which tables pbar6 needs for itself. It creates nothing unless you say so.", CommandEffect.Nothing,
        [
            new("create", "Create what is missing", InputKind.Switch) { Effect = CommandEffect.OwnTables, NeedsPerson = true },
            new("only", "Only these tables", InputKind.List) { Hint = "One per line. Leave it empty for all" },
            new("sql", "Write the statements into this file", InputKind.Text) { Hint = "For your database team, such as pbar6.sql", Effect = CommandEffect.Files },
        ]),
        new("fields", "Find a field", "Shows which scripts use a field, a table or an index.", CommandEffect.Nothing, [new("field", "Field, table or index", InputKind.Text) { IsWord = true, IsRequired = true }]),
        new("indexes", "Look at an index", "Shows the real indices behind a name, and if their documents are in the right one.", CommandEffect.Nothing,
        [
            new("index", "Index", InputKind.Choice) { IsWord = true, IsRequired = true, ChoicesFrom = CommonInputs.FromIndices },
            new("documents", "Documents to look at in each index", InputKind.Number) { Suggestion = "100" },
        ]),
        new("compare", "Compare two indices", "Shows what differs between an old and a new index before a reindex switches.", CommandEffect.Nothing,
        [
            new("old", "Old index", InputKind.Text) { IsWord = true, IsRequired = true, Hint = "The real name, such as orders-v4-2026-12" },
            new("next", "New index", InputKind.Text) { IsWord = true, IsRequired = true, Hint = "The real name, such as orders-v5-2026-12" },
            new("index", "Name in the settings", InputKind.Choice) { IsRequired = true, ChoicesFrom = CommonInputs.FromIndices },
            new("repair", "Repair: copy every document that differs into the new index. This can't be undone", InputKind.Switch) { Effect = CommandEffect.YourData },
            new(DeletePermission.Option, "With the repair, also delete the documents that only the new index has", InputKind.Switch) { Effect = CommandEffect.YourData },
        ]),
        new("test", "Test pbar", "Tests pbar itself in small steps, with made-up records.", CommandEffect.OwnTables, [new("step", "Step", InputKind.Number) { IsWord = true, IsRequired = true }, CommonInputs.MayDelete]),
        new("panels", "Read Grafana panels", "Shows the Grafana panels of a data source with their values.", CommandEffect.Nothing, [new("source", "Data source", InputKind.Choice) { IsWord = true, IsRequired = true, ChoicesFrom = CommonInputs.FromDataSources }]),
        new("settings", "Show settings", "Shows every setting, what it does, and its value.", CommandEffect.Nothing,
        [
            new("json", "Only the values, as JSON", InputKind.Switch),
            new("file", "Write them into this file", InputKind.Text) { Hint = "For OpenShift, such as settings.json", Effect = CommandEffect.Files },
            new("schema", "Write the help for editors again", InputKind.Switch) { Effect = CommandEffect.Files },
        ]),
        new("list", "List scripts", "Shows every script and its owner.", CommandEffect.Nothing, []),
        new("new", "Create a script", "Reads the real tables and writes the first version of a script.", CommandEffect.Files,
        [
            new("script", "Name", InputKind.Text) { IsWord = true, IsRequired = true },
            new("table", "Table", InputKind.Text) { Hint = "DATA-SOURCE/TABLE" },
            new("join", "Join these tables", InputKind.List) { Hint = "One per line, DATA-SOURCE/TABLE" },
            new("index", "Index", InputKind.Choice) { ChoicesFrom = CommonInputs.FromIndices },
            new("topic", "Topic", InputKind.Choice) { ChoicesFrom = CommonInputs.FromTopics },
            new("ask", "Ask these APIs", InputKind.List) { Hint = "One per line, API/PATH" },
            new("dataset", "Dataset", InputKind.Choice) { ChoicesFrom = CommonInputs.FromDatasets },
            new("copy", "Copy everything from", InputKind.Text) { Hint = "An index, or DATA-SOURCE/TABLE" },
            new("compare", "Compare everything with", InputKind.Text) { Hint = "An index, or DATA-SOURCE/TABLE" },
            new("owner", "Owner", InputKind.Text) { ChoicesFrom = CommonInputs.FromUser },
            new("about", "What it does", InputKind.Text),
        ]),
        new("playground", "Start the playground", "Starts databases with made-up orders on this computer, until you stop it.", CommandEffect.Files,
        [
            new("orders", "Number of orders", InputKind.Number) { IsWord = true, Suggestion = "100000" },
            new("real", "Use the real test servers on this computer", InputKind.Switch),
        ]) { KeepsWorking = true },
    ];
}
