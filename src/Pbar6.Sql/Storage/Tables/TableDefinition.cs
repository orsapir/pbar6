namespace Pbar6.Sql.Storage.Tables;

public sealed record TableDefinition(string Name, string Purpose, IReadOnlyList<string> Columns, IReadOnlyList<string> Keys)
{
    public string Body => string.Join(", ", Columns.Concat(Keys));

    public static string NameOf(string column) => column[..column.IndexOf(' ')];
}
