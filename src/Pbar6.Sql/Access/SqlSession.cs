using System.Data.Common;
using System.Globalization;
using Pbar6.Sql.Access.Batching;
using Pbar6.Sql.Dialects;

namespace Pbar6.Sql.Access;

public sealed class SqlSession(DbConnection connection, DbTransaction? transaction, SqlDialect dialect, IStatementBatcher batcher, CancellationToken cancellation)
{
    public SqlDialect Dialect => dialect;

    public async Task<int> Execute(string sql, params SqlArgument[] arguments)
    {
        await using var command = CreateCommand(sql, arguments);
        return await command.ExecuteNonQueryAsync(cancellation);
    }

    public async Task<IReadOnlyList<RowOutcome>> ExecuteRows(string sql, IReadOnlyList<SqlArgument[]> rows)
    {
        if (rows.Count == 0) return [];
        await using var command = CreateCommand(sql, rows[0]);
        return await batcher.Execute(command, rows, cancellation);
    }

    public async Task ExecuteForEach<T>(string sql, IReadOnlyCollection<T> items, Func<T, SqlArgument[]> describe)
    {
        var outcomes = await ExecuteRows(sql, items.Select(describe).ToList());
        if (outcomes.FirstOrDefault(outcome => outcome.Problem is not null)?.Problem is { } problem) throw problem;
    }

    public async Task<List<T>> Read<T>(string sql, Func<SqlRow, T> map, params SqlArgument[] arguments)
    {
        var rows = new List<T>();
        await ReadWhile(sql, row => { rows.Add(map(row)); return true; }, arguments);
        return rows;
    }

    public async Task ReadWhile(string sql, Func<SqlRow, bool> takeAndDecideToContinue, params SqlArgument[] arguments)
    {
        await using var command = CreateCommand(sql, arguments);
        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var row = new SqlRow(reader);
        while (await reader.ReadAsync(cancellation))
            if (!takeAndDecideToContinue(row)) return;
    }

    public async Task<IReadOnlyList<(string Name, Type Type)>> DescribeColumns(string select)
    {
        await using var command = CreateCommand(select, []);
        dialect.ForgetAfterUse(command);
        await using var reader = await command.ExecuteReaderAsync(cancellation);
        return Enumerable.Range(0, reader.FieldCount).Select(column => (reader.GetName(column), reader.GetFieldType(column))).ToList();
    }

    public async Task<long> ReadNumber(string sql, params SqlArgument[] arguments)
    {
        await using var command = CreateCommand(sql, arguments);
        var value = await command.ExecuteScalarAsync(cancellation);
        return value is null or DBNull ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    public Task<long> ReadTime() => ReadNumber($"select {dialect.CurrentTimeInMilliseconds} {dialect.FromNothing}");

    private DbCommand CreateCommand(string sql, IEnumerable<SqlArgument> arguments)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        foreach (var argument in arguments)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = argument.Name;
            parameter.Value = argument.Value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        dialect.Configure(command);
        return command;
    }
}
