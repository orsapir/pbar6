using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class HermeticSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureReady(CancellationToken cancellation) => TaskTables.ForMemory(database).EnsureReady(cancellation);
}
