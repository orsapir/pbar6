using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Sql.Storage;

public sealed class SqlStorageSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureReady(CancellationToken cancellation) => TaskTables.ForRuns(database).EnsureReady(cancellation);
}
