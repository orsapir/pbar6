using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public sealed class CompareChooser : ITemplateChooser
{
    public const string Option = "compare";

    public bool Fits(CommandArguments options) => options.Find(Option) is not null;

    public Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer)
    {
        var (name, first) = (options.RequireWord(0, "a name for the check"), options.Require(Option));
        return options.Find("table") is { } table
            ? CompareRows(name, TableReferenceText.Parse(first), TableReferenceText.Parse(table), describer)
            : CompareDocuments(name, first, options.Require("index"), describer);
    }

    private static Task<IReadOnlyList<(string FileName, string Content)>> CompareDocuments(string name, string first, string second, TableDescriber describer)
    {
        foreach (var index in new[] { first, second }) describer.Settings.FindIndex(index);
        return Task.FromResult<IReadOnlyList<(string, string)>>([("Program.cs", CreateProgram(name, nameof(JsonObject), $"Index(\"{first}\")", $"Index(\"{second}\")", "document => document"))]);
    }

    private static async Task<IReadOnlyList<(string FileName, string Content)>> CompareRows(string name, TableReferenceText first, TableReferenceText second, TableDescriber describer)
    {
        describer.Settings.FindDataSource(second.Connection);
        var table = await describer.Describe(first);
        var program = CreateProgram(name, first.RowName, first.Code, $"Database(\"{second.Connection}\").Table<{first.RowName}>(\"{second.Table}\")", $"{table.Variable} => {table.Variable}, date: {table.DateChoice}");
        return [("Program.cs", program), RowRecord.CreateWholeFile(table)];
    }

    private static string CreateProgram(string name, string record, string first, string second, string values) =>
        $"return await Hermeticity.Chain<{record}>(\"{name}\")\n    .From({first}, {values})\n    .Then({second}, {values})\n    .Run(args);\n";
}
