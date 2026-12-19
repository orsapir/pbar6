using System.Data.Common;
using Pbar6.Core.Problems;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;

namespace Pbar6.Sql.Storage.Tables;

public sealed class TableSet(SqlDatabase database, Func<SqlDialect, IReadOnlyList<TableDefinition>> describe)
{
    public IReadOnlyList<TableDefinition> Tables { get; } = describe(database.Dialect);

    public Task<IReadOnlyList<MissingPart>> FindMissing(CancellationToken cancellation) => database.Query<IReadOnlyList<MissingPart>>(async session =>
    {
        var missing = new List<MissingPart>();
        foreach (var table in Tables) missing.AddRange(Compare(table, await FindColumns(session, table.Name)));
        return missing;
    }, cancellation);

    public async Task EnsureReady(CancellationToken cancellation)
    {
        var missing = await FindMissing(cancellation);
        if (missing.Count == 0) return;
        throw new UserDecisionNeededException($"""
            pbar6 needs {string.Join(", ", missing.Select(part => part.Name))} for itself, and that is not there.
            pbar6 never creates anything by itself. 'pbar init' shows what is needed, and creates it only when you say so.
            """);
    }

    public async Task Create(CancellationToken cancellation, Func<string, bool>? isChosen = null)
    {
        var missing = (await FindMissing(cancellation)).Where(part => isChosen?.Invoke(part.Table) != false).ToList();
        await database.Change(async session =>
        {
            foreach (var part in missing) await session.Execute(part.Column is null ? session.Dialect.CreateTableIfMissing(part.Table, Tables.Single(table => table.Name == part.Table).Body) : part.Statement);
        }, cancellation);
    }

    public Task<IReadOnlyList<string>> ListAllTables(CancellationToken cancellation) => database.Query<IReadOnlyList<string>>(async session => await session.Read(session.Dialect.SelectTableNames, row => row.Text(0)), cancellation);

    private static IEnumerable<MissingPart> Compare(TableDefinition table, IReadOnlySet<string>? columns) => columns is null
        ? [new MissingPart(table.Name, null, $"create table {table.Name} ({table.Body})")]
        : table.Columns.Where(column => !columns.Contains(TableDefinition.NameOf(column))).Select(column => new MissingPart(table.Name, TableDefinition.NameOf(column), $"alter table {table.Name} add {column}"));

    private static async Task<IReadOnlySet<string>?> FindColumns(SqlSession session, string table)
    {
        try
        {
            return (await session.DescribeColumns($"select * from {table} where 1 = 0")).Select(column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (DbException problem) when (session.Dialect.IsMissingTable(problem))
        {
            return null;
        }
    }
}
