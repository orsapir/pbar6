using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Scripting.Apis;

public sealed class ApiRecordReader : IRecordReader
{
    private const string IdPlaceholder = "{id}";

    private readonly ApiClient client;
    private readonly string pathWithId;

    public ApiRecordReader(ApiClient client, string pathWithId)
    {
        if (!pathWithId.Contains(IdPlaceholder)) throw new UserDecisionNeededException($"The path '{pathWithId}' must say where the ID goes, such as /customers/{IdPlaceholder}");
        (this.client, this.pathWithId) = (client, pathWithId);
    }

    public async Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation) =>
        (await Task.WhenAll(ids.Select(id => Read(id, cancellation)))).OfType<SourceRecord>().ToList();

    private async Task<SourceRecord?> Read(string id, CancellationToken cancellation) =>
        await client.Get(pathWithId.Replace(IdPlaceholder, Uri.EscapeDataString(id)), cancellation) is { } fields ? new SourceRecord(id, fields, fields) : null;
}
