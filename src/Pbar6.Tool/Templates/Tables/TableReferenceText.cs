using System.Text.RegularExpressions;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Templates.Tables;

public sealed partial record TableReferenceText(string Connection, string Table)
{
    public string Code => $"Database(\"{Connection}\").Table<{RowName}>(\"{Table}\")";

    public string RowName => Names.ToRowName(Table);

    public static TableReferenceText Parse(string text) => text.Split('/', 2) is [var connection, var table] && TableName().IsMatch(table)
        ? new TableReferenceText(connection, table)
        : throw new UserDecisionNeededException($"'{text}' must look like CONNECTION/TABLE, for example orders-db/CUSTOMERS.");

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_$#]*(\.[A-Za-z][A-Za-z0-9_$#]*)?$")]
    private static partial Regex TableName();
}
