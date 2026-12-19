using Pbar6.Sql.Dialects;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Sql.Storage.Rows;

public static class TaskTable
{
    public const string Name = "PBAR6_TASKS";
    public const string IsOpen = "IS_DONE = 0";
    public const string IsFinished = "IS_DONE = 1";
    public const string ByKey = $"/*+ index({Name}) */";

    public static TableDefinition Describe(SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        return new TableDefinition(Name, "one row for each task of a run",
        [
            $"RUN_ID {number} not null",
            $"IS_DONE {number} default 0 not null",
            $"TASK_NO {number} not null",
            $"PHASE {number} not null",
            $"AFTER_ID {shortText}",
            $"UP_TO_ID {shortText}",
            $"REACHED_ID {shortText}",
            $"ONLY_IDS {longText}",
            $"WORKER {shortText}",
            $"LEASE_NO {number} default 0 not null",
            $"LEASE_UNTIL {number} default 0 not null",
            $"STARTS {number} default 0 not null",
            $"SCRIPT_VERSION {shortText}",
            $"FINISHED_AT {number}",
            .. CountColumns.Definitions(number),
        ],
        ["primary key (RUN_ID, IS_DONE, TASK_NO)"]);
    }
}
