using Pbar6.Core.Problems;

namespace Pbar6.Tool.Templates.Tables;

public sealed record TableReferenceText(string Connection, string Table)
{
    public string Code => $"Database(\"{Connection}\").Table<{RowName}>(\"{Table}\")";

    public string RowName => Names.ToRowName(Table);

    public static TableReferenceText Parse(string text) => text.Split('/', 2) is [var connection, var table]
        ? new TableReferenceText(connection, table)
        : throw new UserDecisionNeededException($"'{text}' must look like CONNECTION/TABLE, for example orders-db/CUSTOMERS.");
}
