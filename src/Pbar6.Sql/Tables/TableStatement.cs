using Pbar6.Sql.Access;

namespace Pbar6.Sql.Tables;

public sealed record TableStatement(string Sql, SqlArgument[] Arguments);
