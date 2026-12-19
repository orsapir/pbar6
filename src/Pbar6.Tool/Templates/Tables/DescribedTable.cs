namespace Pbar6.Tool.Templates.Tables;

public sealed record DescribedTable(TableReferenceText Reference, IReadOnlyList<TableColumn> Columns)
{
    private const string CreationMark = "CREAT";
    private const string UnknownDate = "NameTheDateHere";

    public string Variable => Names.ToVariable(Reference.RowName);

    public TableColumn? DateColumn => DateColumns.FirstOrDefault(column => column.Name.Contains(CreationMark, StringComparison.OrdinalIgnoreCase)) ?? (DateColumns.Count() == 1 ? DateColumns.Single() : null);

    public string DateLine => $"    .DateField({Variable} => {Variable}.{DateColumn?.PropertyName ?? UnknownDate})\n";

    private IEnumerable<TableColumn> DateColumns => Columns.Where(column => column.TypeName.StartsWith(nameof(DateTime), StringComparison.Ordinal));

    public string IdProperty => Reference.RowName + "Id";
}
