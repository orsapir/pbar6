namespace Pbar6.Tool.Templates.Tables;

public sealed record DescribedTable(TableReferenceText Reference, IReadOnlyList<TableColumn> Columns)
{
    public string Variable => Names.ToVariable(Reference.RowName);

    public string IdProperty => Reference.RowName + "Id";
}
