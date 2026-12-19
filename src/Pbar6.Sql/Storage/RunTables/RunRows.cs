using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.RunTables;

public static class RunRows
{
    public const string RunTable = "PBAR6_RUN";
    public const string DatesTable = "PBAR6_RUN_DATES";
    public const string Select = $"select {Columns}, FROM_TIME, UNTIL_TIME, CREATED_AT from {RunTable} left join {DatesTable} on RUN_ID = ID";
    public const string SelectWithoutDates = $"select {Columns}, null as FROM_TIME, null as UNTIL_TIME, CREATED_AT from {RunTable}";
    public const int CreatedAtColumn = 13;

    private const string Columns = "ID, NAME, SCRIPT_NAME, SCRIPT_VERSION, PHASE, RUN_STATE, REASON, FORMATS, RECORD_COUNT, SCOPE_UP_TO, STRUCTURE";

    public static RunInfo Read(SqlRow row) => new(
        row.Number(0), row.Text(1), row.Text(2), row.Text(3), (RunPhase)row.Number(4), Enum.Parse<RunState>(row.Text(5)), row.TextOrNull(6), row.Text(7), row.Number(8), new KeyRange(null, row.TextOrNull(9)), row.TextOrNull(10),
        TimeWindow.FromMilliseconds(row.NumberOrNull(11), row.NumberOrNull(12)));
}
