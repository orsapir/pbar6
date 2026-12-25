using System.Data.Common;
using System.Globalization;
using Oracle.ManagedDataAccess.Client;
using Pbar6.Sql.Access;
using Pbar6.Sql.Access.Batching;

namespace Pbar6.Oracle;

public sealed class OracleArrayBatcher : IStatementBatcher
{
    private const int ErrorsInArray = 24381;
    private const int FirstServerThatCountsEachRow = 12;

    public async Task<IReadOnlyList<RowOutcome>> Execute(DbCommand command, IReadOnlyList<SqlArgument[]> rows, CancellationToken cancellation)
    {
        var oracleCommand = (OracleCommand)command;
        if (OracleType.ReadMainNumber(oracleCommand.Connection.ServerVersion) >= FirstServerThatCountsEachRow) return await ExecuteTogether(oracleCommand, rows, cancellation);
        var outcomes = new List<RowOutcome>(rows.Count);
        foreach (var row in rows) outcomes.AddRange(await ExecuteTogether(oracleCommand, [row], cancellation));
        return outcomes;
    }

    private static async Task<IReadOnlyList<RowOutcome>> ExecuteTogether(OracleCommand oracleCommand, IReadOnlyList<SqlArgument[]> rows, CancellationToken cancellation)
    {
        oracleCommand.ArrayBindCount = rows.Count;
        foreach (var (argument, index) in rows[0].Select((argument, index) => (argument, index)))
        {
            var parameter = oracleCommand.Parameters[argument.Name];
            var values = rows.Select(row => Simplify(row[index].Value)).ToArray();
            OracleParameterTypes.Apply(parameter, values);
            parameter.Value = values;
        }
        var (changedRows, problems) = await ExecuteAndCollectProblems(oracleCommand, cancellation);
        return rows.Select((_, index) => new RowOutcome(rows.Count == 1 ? changedRows : (int)(oracleCommand.ArrayBindRowsAffected?.ElementAtOrDefault(index) ?? 0), problems.GetValueOrDefault(index))).ToList();
    }

    private static async Task<(int ChangedRows, IReadOnlyDictionary<int, OracleException> Problems)> ExecuteAndCollectProblems(OracleCommand command, CancellationToken cancellation)
    {
        try
        {
            return (await command.ExecuteNonQueryAsync(cancellation), new Dictionary<int, OracleException>());
        }
        catch (OracleException problem) when (command.ArrayBindCount == 1 && OracleProblems.BelongToOneRow.Contains(problem.Number))
        {
            return (0, new Dictionary<int, OracleException> { [0] = problem });
        }
        catch (OracleException problem) when (problem.Number == ErrorsInArray || problem.Errors.Cast<OracleError>().Any(error => error.ArrayBindIndex >= 0 && error.Number != 0 && command.ArrayBindCount > 1 && IsRowProblem(error)))
        {
            return (0, problem.Errors.Cast<OracleError>().Where(error => error.Number != ErrorsInArray).GroupBy(error => error.ArrayBindIndex).ToDictionary(group => group.Key, _ => problem));
        }
    }

    private static bool IsRowProblem(OracleError error) => OracleProblems.BelongToOneRow.Contains(error.Number);

    private static object Simplify(object? value) => value switch
    {
        null => DBNull.Value,
        int or long or short or double or float => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
        _ => value,
    };
}
