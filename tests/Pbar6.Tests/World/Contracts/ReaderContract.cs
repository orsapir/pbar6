using Pbar6.Core.Databases.Sources;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.World.Contracts;

public static class ReaderContract
{
    public static async Task Check(IRecordReader reader, IReadOnlyList<string> expectedIds, string unknownId)
    {
        var asked = new[] { expectedIds[^1], unknownId, expectedIds[0] };
        var found = await reader.ReadByIds(asked, CancellationToken.None);
        Expect.That(found.Select(record => record.Id).ToHashSet().SetEquals([expectedIds[0], expectedIds[^1]]), $"only the records that exist, but there is {string.Join(", ", found.Select(record => record.Id))}");
        Expect.That(found.All(record => record.Fields.Count > 0), "records with fields");
        Expect.Equal(0, (await reader.ReadByIds([], CancellationToken.None)).Count, "records when no ID is asked");
    }
}
