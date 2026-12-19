using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Scripting.OwnTables;

public sealed record NeededTables(string DataSource, TableSet Set);
