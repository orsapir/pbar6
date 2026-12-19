using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Kafka.Storing.Tables;

public static partial class MessageTable
{
    public static string EnsureValid(string table) => Name().IsMatch(table) ? table : throw new UserDecisionNeededException($"'{table}' can't be the name of a table.");

    public static TableSet ForStore(SqlDatabase database, string table) => new(database, dialect => [Describe(table, dialect), MemoryTable.Describe(dialect)]);

    private static TableDefinition Describe(string table, SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        return new TableDefinition(EnsureValid(table), "one row for each kept message of a topic",
        [
            $"PARTITION_NO {number} not null",
            $"OFFSET_NO {number} not null",
            $"SENT_AT {number} not null",
            $"RECORD_ID {shortText}",
            $"MESSAGE_KEY {shortText}",
            $"BODY {longText}",
            $"CAPTURED_AT {number} not null",
        ],
        ["primary key (PARTITION_NO, OFFSET_NO)", "unique (RECORD_ID, PARTITION_NO, OFFSET_NO)", "unique (CAPTURED_AT, PARTITION_NO, OFFSET_NO)"]);
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_$#]*(\.[A-Za-z][A-Za-z0-9_$#]*)?$")]
    private static partial Regex Name();
}
