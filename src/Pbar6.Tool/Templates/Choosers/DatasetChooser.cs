using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public sealed class DatasetChooser : ITemplateChooser
{
    public bool Fits(CommandArguments options) => options.Find("dataset") is not null;

    public async Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer)
    {
        var dataset = options.Require("dataset");
        var settings = describer.Settings.FindDataset(dataset);
        var table = await describer.Describe(new TableReferenceText(settings.DataSource, settings.Table));
        var field = $"{table.Variable} => {table.Variable}.{table.Columns[^1].PropertyName}";
        return
        [
            RowRecord.CreateFile(table.Reference.RowName, table.Columns),
            ("Program.cs", $"""
                return await Reflow.Table<{table.Reference.RowName}>("{dataset}")
                {table.DateLine.TrimEnd()}
                    .Set({field}, {table.Variable} => throw new NotImplementedException("Write the rule here"))
                    .Run(args);

                """.ReplaceLineEndings("\n")),
        ];
    }
}
