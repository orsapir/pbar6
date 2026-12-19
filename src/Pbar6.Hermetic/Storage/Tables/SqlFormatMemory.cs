using Pbar6.Core.Formats;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlFormatMemory(SqlDatabase database) : IFormatMemory
{
    private const string Kind = "format";

    public Task<FormatProfile?> Find(string chain, string link, CancellationToken cancellation) => database.Query(async session =>
        await new MemoryShelf(session, Kind, chain).Find(link) is { } row ? FormatProfile.FromJson(row.Body!) : null, cancellation);

    public Task Save(string chain, string link, FormatProfile profile, CancellationToken cancellation) => database.Change(session =>
        new MemoryShelf(session, Kind, chain).Add([new MemoryRow(link, profile.ToJson())]), cancellation);
}
