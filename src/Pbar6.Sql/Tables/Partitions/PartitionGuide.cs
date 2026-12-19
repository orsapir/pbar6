using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables.Partitions;

public sealed class PartitionGuide(SqlDatabase database, TableMapping mapping, string? knownColumn = null)
{
    private readonly SemaphoreSlim asking = new(1);
    private string? partitionColumn = knownColumn;
    private bool wasAsked = knownColumn is not null;

    public RecentTimes Times { get; } = new();

    public PartitionTime? Known { get; private set; }

    private ColumnMapping? DateField { get; set; }

    public void UseDateField(ColumnMapping column)
    {
        DateField = column;
        Known = null;
    }

    public async Task<PartitionTime?> Find(CancellationToken cancellation)
    {
        if (Known is not null) return Known;
        await asking.WaitAsync(cancellation);
        try
        {
            if (!wasAsked) partitionColumn = await AskDatabase(cancellation);
            wasAsked = true;
            var column = mapping.Columns.FirstOrDefault(column => column.Name.Equals(partitionColumn, StringComparison.OrdinalIgnoreCase));
            return Known = column is not null && (column.Type == typeof(DateTime) || column == DateField) ? new PartitionTime(database.Dialect, column) : null;
        }
        finally
        {
            asking.Release();
        }
    }

    public async Task<string?> FindUnreadColumn(CancellationToken cancellation)
    {
        await Find(cancellation);
        return mapping.Columns.Any(column => column.Name.Equals(partitionColumn, StringComparison.OrdinalIgnoreCase)) ? null : partitionColumn;
    }

    private async Task<string?> AskDatabase(CancellationToken cancellation)
    {
        if (database.Dialect.SelectPartitionColumn is not { } sql) return null;
        var name = mapping.Table.ToUpperInvariant().Split('.');
        return (await database.Query(session => session.Read(sql, row => row.Text(0), ("table_owner", name.Length > 1 ? name[0] : null), ("table_name", name[^1])), cancellation)).FirstOrDefault();
    }
}
