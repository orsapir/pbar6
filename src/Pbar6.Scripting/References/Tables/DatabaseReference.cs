namespace Pbar6.Scripting.References.Tables;

public sealed record DatabaseReference(string Connection)
{
    public TableReference<TRow> Table<TRow>(string table) where TRow : class => new(Connection, table);
}
