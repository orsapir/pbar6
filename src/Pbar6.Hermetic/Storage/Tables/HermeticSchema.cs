using Pbar6.Core.Storage;
using Pbar6.Sql.Access;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class HermeticSchema(SqlDatabase database) : IStorageSchema
{
    public Task EnsureCreated(CancellationToken cancellation) => database.Change(async session =>
    {
        var (number, shortText, longText) = (session.Dialect.NumberType, session.Dialect.ShortTextType, session.Dialect.LongTextType);
        await Create(session, "PBAR6_DIFFERENCE", $"CHAIN {shortText} not null, STEP {shortText} not null, RECORD_ID {shortText} not null, FIELD {shortText} not null, PATTERN {shortText} not null, LEFT_VALUE {longText}, RIGHT_VALUE {longText}, FIRST_SEEN {number} not null, LAST_SEEN {number} not null, primary key (CHAIN, STEP, RECORD_ID, FIELD)");
        await Create(session, "PBAR6_DIFFERENCE_RULE", $"CHAIN {shortText} not null, STEP {shortText} not null, FIELD {shortText} not null, PATTERN {shortText} not null, VERDICT {shortText} not null, REASON {longText} not null, APPROVED_BY {shortText}, primary key (CHAIN, STEP, FIELD, PATTERN)");
        await Create(session, "PBAR6_LINK_FORMAT", $"CHAIN {shortText} not null, LINK {shortText} not null, FORMATS {longText} not null, primary key (CHAIN, LINK)");
    }, cancellation);

    private static Task Create(SqlSession session, string table, string columns) => session.Execute(session.Dialect.CreateTableIfMissing(table, columns));
}
