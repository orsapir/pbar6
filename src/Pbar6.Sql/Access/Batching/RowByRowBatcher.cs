using System.Data.Common;

namespace Pbar6.Sql.Access.Batching;

public sealed class RowByRowBatcher : IStatementBatcher
{
    public async Task<IReadOnlyList<RowOutcome>> Execute(DbCommand command, IReadOnlyList<SqlArgument[]> rows, CancellationToken cancellation)
    {
        await command.PrepareAsync(cancellation);
        var outcomes = new List<RowOutcome>(rows.Count);
        foreach (var row in rows)
        {
            foreach (var argument in row) command.Parameters[argument.Name].Value = argument.Value ?? DBNull.Value;
            outcomes.Add(await ExecuteRow(command, cancellation));
        }
        return outcomes;
    }

    private static async Task<RowOutcome> ExecuteRow(DbCommand command, CancellationToken cancellation)
    {
        try { return new RowOutcome(await command.ExecuteNonQueryAsync(cancellation)); }
        catch (DbException problem) when (!problem.IsTransient) { return new RowOutcome(0, problem); }
    }
}
