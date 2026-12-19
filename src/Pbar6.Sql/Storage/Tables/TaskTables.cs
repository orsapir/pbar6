using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;
using Pbar6.Sql.Storage.RunTables;

namespace Pbar6.Sql.Storage.Tables;

public static class TaskTables
{
    public static TableSet ForRuns(SqlDatabase database) => new(database, dialect => [RunRows.Describe(dialect), TaskTable.Describe(dialect), MemoryTable.Describe(dialect)]);

    public static TableSet ForMemory(SqlDatabase database) => new(database, dialect => [MemoryTable.Describe(dialect)]);
}
