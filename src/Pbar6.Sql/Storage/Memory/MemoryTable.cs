using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Sql.Storage.Memory;

public static class MemoryTable
{
    public const string Name = "PBAR6_MEMORY";
    public const long NoRun = 0;
    public const string NoPlace = "-";

    public static TableDefinition Describe(SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        return new TableDefinition(Name, "everything else that pbar6 remembers, such as decisions and schedules",
        [
            $"RUN_ID {number} not null",
            $"KIND {shortText} not null",
            $"PLACE {shortText} not null",
            $"ITEM {shortText} not null",
            $"STATE {shortText}",
            $"NUMBER_VALUE {number}",
            $"BODY {longText}",
            $"REMARK {longText}",
        ],
        ["primary key (RUN_ID, KIND, PLACE, ITEM)"]);
    }

    public static async Task<bool> Exists(SqlSession session) => (await session.Read(session.Dialect.SelectTableNames, row => row.Text(0))).Contains(Name);
}
