using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;
using Pbar6.Sql.Storage.RunTables;

namespace Pbar6.Sql.Storage;

public sealed class SqlStorageSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureCreated(CancellationToken cancellation) => database.Change(async session =>
    {
        await session.Execute(session.Dialect.CreateTableIfMissing(RunRows.Table, RunRows.Describe(session.Dialect)));
        await session.Execute(session.Dialect.CreateTableIfMissing(TaskTable.Name, TaskTable.Describe(session.Dialect)));
        await MemoryTable.CreateIfMissing(session);
    }, cancellation);
}
