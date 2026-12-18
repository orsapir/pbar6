using Pbar6.Core.Formats;
using Pbar6.Sql.Access;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlFormatMemory(SqlDatabase database) : IFormatMemory
{
    public Task<FormatProfile?> Find(string chain, string link, CancellationToken cancellation) => database.Query(async session =>
        (await session.Read("select FORMATS from PBAR6_LINK_FORMAT where CHAIN = :chain and LINK = :link", row => FormatProfile.FromJson(row.Text(0)), ("chain", chain), ("link", link))).FirstOrDefault(), cancellation);

    public Task Save(string chain, string link, FormatProfile profile, CancellationToken cancellation) => database.Change(session =>
        session.Execute("insert into PBAR6_LINK_FORMAT (CHAIN, LINK, FORMATS) values (:chain, :link, :formats)", ("chain", chain), ("link", link), ("formats", profile.ToJson())), cancellation);
}
