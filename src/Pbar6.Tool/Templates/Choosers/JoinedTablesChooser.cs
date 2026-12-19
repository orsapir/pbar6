using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates.Choosers;

public sealed class JoinedTablesChooser : ITemplateChooser
{
    public bool Fits(CommandArguments options) => options.Find("table") is not null;

    public async Task<IReadOnlyList<(string FileName, string Content)>> CreateFiles(CommandArguments options, TableDescriber describer)
    {
        var source = await describer.Describe(TableReferenceText.Parse(options.Require("table")));
        var joined = new List<DescribedTable>();
        foreach (var text in options.FindAll("join")) joined.Add(await describer.Describe(TableReferenceText.Parse(text)));
        var keys = joined.Select(table => FindKey(source, table)).ToList();
        var neededColumns = source.Columns.Where(column => column.PropertyName == source.IdProperty || column == source.DateColumn || keys.Contains(column.PropertyName) || joined.Count == 0);
        return
        [
            ("Program.cs", CreateProgram(source, joined, keys, ChooseTarget(options))),
            RowRecord.CreateFile(source.Reference.RowName, neededColumns),
            .. joined.Select(table => RowRecord.CreateFile(table.Reference.RowName, table.Columns)),
        ];
    }

    private static string FindKey(DescribedTable source, DescribedTable joined) =>
        source.Columns.FirstOrDefault(column => column.PropertyName == joined.IdProperty)?.PropertyName
        ?? throw new UserDecisionNeededException($"{source.Reference.Table} has no column that looks like the ID of {joined.Reference.Table} ({joined.IdProperty}).");

    private static string ChooseTarget(CommandArguments options) => options.Find("topic") is { } topic ? $"Send(Topic(\"{topic}\")" : $"Update(Index(\"{options.Require("index")}\")";

    private static string CreateProgram(DescribedTable source, IReadOnlyList<DescribedTable> joined, IReadOnlyList<string> keys, string target)
    {
        var joins = joined.Zip(keys, (table, key) => $"    .Join({table.Reference.Code}, {source.Variable} => {source.Variable}.{key})\n");
        var variables = joined.Prepend(source).Select(table => table.Variable).ToList();
        var parameters = variables.Count == 1 ? variables[0] : $"({string.Join(", ", variables)})";
        var fields = ProposeFields(joined.Count == 0 ? [source] : joined);
        var dates = source.DateColumn is { } date ? $"    .DateField({source.Variable} => {source.Variable}.{date.PropertyName})\n" : "";
        return $"return await Reflow.From({source.Reference.Code})\n{dates}{string.Concat(joins)}    .{target}, {parameters} => new\n    {{\n{string.Concat(fields.Select(field => $"        {field},\n"))}    }})\n    .Run(args);\n";
    }

    private static IEnumerable<string> ProposeFields(IReadOnlyList<DescribedTable> tables)
    {
        var columns = tables.SelectMany(table => table.Columns.Where(column => column.PropertyName != table.IdProperty).Select(column => (Table: table, column.PropertyName))).ToList();
        var ambiguousNames = columns.GroupBy(column => column.PropertyName).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        return columns.Select(column => (ambiguousNames.Contains(column.PropertyName) ? $"{column.Table.Reference.RowName}{column.PropertyName} = " : "") + $"{column.Table.Variable}.{column.PropertyName}");
    }
}
