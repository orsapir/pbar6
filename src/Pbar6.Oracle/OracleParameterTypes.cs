using Oracle.ManagedDataAccess.Client;

namespace Pbar6.Oracle;

internal static class OracleParameterTypes
{
    private const int LongestSimpleText = 1_000;

    public static void Apply(OracleParameter parameter, IReadOnlyCollection<object?> values)
    {
        if (values.Any(value => value is DateTime)) parameter.OracleDbType = OracleDbType.TimeStamp;
        else if (values.Any(value => value is string text && text.Length > LongestSimpleText)) parameter.OracleDbType = OracleDbType.Clob;
        else if (values.All(value => value is null or DBNull or string)) parameter.OracleDbType = OracleDbType.Varchar2;
        else parameter.OracleDbType = OracleDbType.Decimal;
    }
}
