using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class HermeticSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureCreated(CancellationToken cancellation) => database.Change(MemoryTable.CreateIfMissing, cancellation);
}
