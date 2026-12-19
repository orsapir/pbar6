using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Storage.Rows;
using Pbar6.Sql.Storage.RunTables;

namespace Pbar6.Sql.Storage;

public sealed class SqlStorageSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureCreated(CancellationToken cancellation) => database.Change(async session =>
    {
        foreach (var (table, columns) in DescribeTables(session.Dialect))
            await session.Execute(session.Dialect.CreateTableIfMissing(table, columns));
    }, cancellation);

    private static IEnumerable<(string Table, string Columns)> DescribeTables(SqlDialect dialect)
    {
        var (number, shortText, longText) = (dialect.NumberType, dialect.ShortTextType, dialect.LongTextType);
        yield return ("PBAR6_RUN", $"ID {number} not null primary key, NAME {shortText} not null unique, SCRIPT_NAME {shortText} not null, SCRIPT_VERSION {shortText} not null, ACTIVE_SCRIPT {shortText} unique, PHASE {number} not null, RUN_STATE {shortText} not null, REASON {longText}, FORMATS {longText} not null, RECORD_COUNT {number} not null, SCOPE_UP_TO {shortText}, STRUCTURE {shortText}, CREATED_AT {number} not null");
        yield return (RunRows.DatesTable, $"RUN_ID {number} not null primary key, FROM_TIME {number}, UNTIL_TIME {number}");
        yield return ("PBAR6_CHUNK", $"RUN_ID {number} not null, CHUNK_NO {number} not null, PHASE {number} not null, AFTER_ID {shortText}, UP_TO_ID {shortText}, REACHED_ID {shortText}, ONLY_IDS {longText}, WORKER {shortText}, LEASE_NO {number} default 0 not null, LEASE_UNTIL {number} default 0 not null, STARTS {number} default 0 not null, {CountColumns.Definitions(number)}, primary key (RUN_ID, CHUNK_NO)");
        yield return ("PBAR6_FINISHED_CHUNK", $"RUN_ID {number} not null, CHUNK_NO {number} not null, PHASE {number} not null, AFTER_ID {shortText}, UP_TO_ID {shortText}, ONLY_IDS {longText}, WORKER {shortText}, SCRIPT_VERSION {shortText}, FINISHED_AT {number} not null, {CountColumns.Definitions(number)}, primary key (RUN_ID, CHUNK_NO)");
        yield return ("PBAR6_ATTENTION", $"RUN_ID {number} not null, RECORD_ID {shortText} not null, ITEM_STATE {shortText} not null, REASON {longText} not null, ACCEPTED_BY {shortText}, REMARK {longText}, primary key (RUN_ID, RECORD_ID)");
        yield return ("PBAR6_HISTORY", $"RUN_ID {number} not null, TARGET {shortText} not null, RECORD_ID {shortText} not null, ADDED_BY_RUN {number} not null, FIELDS {longText} not null, primary key (RUN_ID, TARGET, RECORD_ID)");
        yield return ("PBAR6_ANSWER", $"RUN_ID {number} not null, API {shortText} not null, QUESTION_KEY {shortText} not null, ANSWER {longText} not null, primary key (RUN_ID, API, QUESTION_KEY)");
        yield return ("PBAR6_SENT", $"RUN_ID {number} not null, TOPIC {shortText} not null, RECORD_ID {shortText} not null, BODY {longText} not null, PLACE {shortText} not null, primary key (RUN_ID, TOPIC, RECORD_ID)");
        yield return ("PBAR6_WORKER", $"RUN_ID {number} not null, WORKER {shortText} not null, SEEN_AT {number} not null, primary key (RUN_ID, WORKER)");
    }
}
