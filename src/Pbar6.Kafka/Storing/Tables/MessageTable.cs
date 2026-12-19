using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Sql.Dialects;

namespace Pbar6.Kafka.Storing.Tables;

public static partial class MessageTable
{
    public static string EnsureValid(string table) => Name().IsMatch(table) ? table : throw new UserDecisionNeededException($"'{table}' can't be the name of a table.");

    public static IEnumerable<(string Table, string Columns)> Describe(string table, SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        yield return (table, $"PARTITION_NO {number} not null, OFFSET_NO {number} not null, SENT_AT {number} not null, RECORD_ID {shortText}, MESSAGE_KEY {shortText}, BODY {longText}, CAPTURED_AT {number} not null, primary key (PARTITION_NO, OFFSET_NO), unique (RECORD_ID, PARTITION_NO, OFFSET_NO), unique (CAPTURED_AT, PARTITION_NO, OFFSET_NO)");
        yield return ("PBAR6_STORE_POSITION", $"STORE_TABLE {shortText} not null, PARTITION_NO {number} not null, NEXT_OFFSET {number} not null, primary key (STORE_TABLE, PARTITION_NO)");
        yield return ("PBAR6_STORE_GAP", $"STORE_TABLE {shortText} not null, PARTITION_NO {number} not null, FROM_OFFSET {number} not null, TO_OFFSET {number} not null, NOTICED_AT {number} not null, primary key (STORE_TABLE, PARTITION_NO, FROM_OFFSET)");
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_$#]*(\.[A-Za-z][A-Za-z0-9_$#]*)?$")]
    private static partial Regex Name();
}
