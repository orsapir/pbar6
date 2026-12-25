using Pbar6.Tool.Templates.Tables;

namespace Pbar6.Tool.Templates;

public static class RowRecord
{
    public static (string FileName, string Content) CreateFile(string rowName, IEnumerable<TableColumn> columns)
    {
        var properties = columns.Select(column => $"    public {column.TypeName} {column.PropertyName} {{ get; init; }}{(column.TypeName == "string" ? " = \"\";" : "")}\n");
        return ($"{rowName}.cs", $"public sealed record {rowName}\n{{\n{string.Concat(properties)}}}\n");
    }

    public static (string FileName, string Content) CreateWholeFile(DescribedTable table) =>
        CreateFile(table.Reference.RowName, table.Columns.Select(column => column.PropertyName == table.IdProperty ? column : AcceptEveryValue(column)));

    private static TableColumn AcceptEveryValue(TableColumn column) => column with { TypeName = column.TypeName.TrimEnd('?') is var type && type is "long" or "double" ? "decimal?" : $"{type}?" };
}
