using System.Data.Common;

namespace Pbar6.Sql.Access.Batching;

public interface IStatementBatcher
{
    Task<IReadOnlyList<RowOutcome>> Execute(DbCommand command, IReadOnlyList<SqlArgument[]> rows, CancellationToken cancellation);
}
