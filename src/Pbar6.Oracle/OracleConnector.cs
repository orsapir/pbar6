using Oracle.ManagedDataAccess.Client;
using Pbar6.Sql.Access;

namespace Pbar6.Oracle;

public static class OracleConnector
{
    public static SqlDatabase Connect(string connectionText) => new(OracleClientFactory.Instance, connectionText, new OracleDialect(), new OracleArrayBatcher());
}
