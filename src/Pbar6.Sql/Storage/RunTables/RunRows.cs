using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Sql.Storage.RunTables;

public static class RunRows
{
    public const string Table = "PBAR6_RUNS";
    public const string Select = $"select ID, NAME, SCRIPT_NAME, SCRIPT_VERSION, PHASE, RUN_STATE, REASON, FORMATS, RECORD_COUNT, SCOPE_UP_TO, STRUCTURE, FROM_TIME, UNTIL_TIME, KEEPS_OLD_VALUES, CREATED_AT from {Table}";
    public const int CreatedAtColumn = 14;

    public static TableDefinition Describe(SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        return new TableDefinition(Table, "one row for each run",
        [
            $"ID {number} not null primary key",
            $"NAME {shortText} not null unique",
            $"SCRIPT_NAME {shortText} not null",
            $"SCRIPT_VERSION {shortText} not null",
            $"ACTIVE_SCRIPT {shortText} unique",
            $"PHASE {number} not null",
            $"RUN_STATE {shortText} not null",
            $"REASON {longText}",
            $"FORMATS {longText} not null",
            $"RECORD_COUNT {number} not null",
            $"SCOPE_UP_TO {shortText}",
            $"STRUCTURE {shortText}",
            $"FROM_TIME {number}",
            $"UNTIL_TIME {number}",
            $"KEEPS_OLD_VALUES {number} default 0 not null",
            $"CREATED_AT {number} not null",
        ],
        []);
    }

    public static RunInfo Read(SqlRow row) => new(
        row.Number(0), row.Text(1), row.Text(2), row.Text(3), (RunPhase)row.Number(4), Enum.Parse<RunState>(row.Text(5)), row.TextOrNull(6), row.Text(7), row.Number(8), new KeyRange(null, row.TextOrNull(9)), row.TextOrNull(10),
        TimeWindow.FromMilliseconds(row.NumberOrNull(11), row.NumberOrNull(12)), row.Number(13) == 1);
}
