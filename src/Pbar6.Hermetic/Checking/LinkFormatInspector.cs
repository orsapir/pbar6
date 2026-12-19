using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Formats;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Hermetic.Checking;

public sealed class LinkFormatInspector(string linkName, IRecordSource records)
{
    private static readonly BatchLimit PageSize = new(1_000, 16_000_000);

    public async Task<FormatProfile> Learn(int recordCount, CancellationToken cancellation)
    {
        var profile = new FormatProfile();
        profile.Learn(linkName, (await records.ReadNext(KeyRange.Everything, new BatchLimit(recordCount, long.MaxValue), cancellation)).Select(record => record.Fields));
        return profile;
    }

    public async Task<IReadOnlyList<FoundDifference>> FindUnknownFormats(FormatProfile profile, CancellationToken cancellation)
    {
        var guard = new FormatGuard(profile, new HashSet<string>());
        var found = new List<FoundDifference>();
        var range = KeyRange.Everything;
        while (await records.ReadNext(range, PageSize, cancellation) is { Count: > 0 } page)
        {
            foreach (var record in page)
                foreach (var (name, value) in record.Fields)
                    if (guard.FindUnknownFormat(linkName, RecordChange.Update(record.AsStored(), new JsonObject { [name] = value?.DeepClone() }, [])) is not null)
                        found.Add(new FoundDifference(linkName, record.Id, name, $"new format: {FormatClassifier.Describe(value)}", string.Join(" or ", profile.Targets[linkName].Fields[name].Seen), FormatClassifier.Shorten(value)));
            range = range with { AfterId = page[^1].Position };
        }
        return found;
    }
}
