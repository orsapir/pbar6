using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public sealed class CopyChooser : ITemplateChooser
{
    public bool Fits(CommandArguments options) => options.Find("copy") is not null;

    public Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer) =>
        options.Find("table") is { } table ? CopyRows(TableReferenceText.Parse(options.Require("copy")), TableReferenceText.Parse(table), describer) : CopyDocuments(options.Require("copy"), options.Require("index"), describer);

    private static Task<IReadOnlyList<(string FileName, string Content)>> CopyDocuments(string source, string target, TableDescriber describer)
    {
        foreach (var index in new[] { source, target }) describer.Settings.FindIndex(index);
        return Task.FromResult<IReadOnlyList<(string, string)>>([("Program.cs", CreateProgram($"Index(\"{source}\")", "", $"Index(\"{target}\")", "document"))]);
    }

    private static async Task<IReadOnlyList<(string FileName, string Content)>> CopyRows(TableReferenceText source, TableReferenceText target, TableDescriber describer)
    {
        describer.Settings.FindDataSource(target.Connection);
        var table = await describer.Describe(source);
        var record = source.RowName;
        return
        [
            ("Program.cs", CreateProgram(source.Code, table.DateLine, $"Database(\"{target.Connection}\").Table<{record}>(\"{target.Table}\")", table.Variable)),
            RowRecord.CreateFile(record, table.Columns.Select(column => column.PropertyName == table.IdProperty ? column : AcceptEveryValue(column))),
        ];
    }

    private static string CreateProgram(string source, string dateLine, string target, string variable) =>
        $"return await Reflow.From({source})\n{dateLine}    .Update({target}, {variable} => {variable})\n    .InsertMissing()\n    .Run(args);\n";

    private static TableColumn AcceptEveryValue(TableColumn column) => column with { TypeName = column.TypeName.TrimEnd('?') is var type && type is "long" or "double" ? "decimal?" : $"{type}?" };
}
