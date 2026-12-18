using System.Data.Common;

namespace Pbar6.Sql.Access.Batching;

public sealed record RowOutcome(int AffectedRows, DbException? Problem = null);
