using System.Runtime.CompilerServices;
using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Records.Reading;
using Pbar6.Hermetic.Checking.Chains;

namespace Pbar6.Hermetic.Checking;

public sealed class StepInspector(ChainStep step)
{
    private static readonly BatchLimit PageSize = new(1_000, 16_000_000);

    private readonly Dictionary<string, long> listed = [];

    public IReadOnlyDictionary<string, long> Listed => listed;

    public async IAsyncEnumerable<FoundDifference> Inspect([EnumeratorCancellation] CancellationToken cancellation)
    {
        if (step.Left.Listable is { } listableLeft)
            await foreach (var page in ReadPages(step.Left.Name, listableLeft, cancellation))
            {
                var right = await ReadSameRecords(step.Right, page, cancellation);
                foreach (var difference in page.SelectMany(left => Compare(left.Id, left, right.GetValueOrDefault(left.Id)))) yield return difference;
            }
        if (step.Right.Listable is { } listableRight)
            await foreach (var page in ReadPages(step.Right.Name, listableRight, cancellation))
            {
                var left = await ReadSameRecords(step.Left, page, cancellation);
                var notComparedYet = step.Left.Listable is null ? page : page.Where(record => !left.ContainsKey(record.Id));
                foreach (var difference in notComparedYet.SelectMany(right => Compare(right.Id, left.GetValueOrDefault(right.Id), right))) yield return difference;
            }
    }

    public async Task<IReadOnlyList<FoundDifference>> InspectRecord(string id, CancellationToken cancellation)
    {
        var left = (await step.Left.Records.ReadByIds([id], cancellation)).SingleOrDefault();
        var right = (await step.Right.Records.ReadByIds([id], cancellation)).SingleOrDefault();
        return Compare(id, left, right).ToList();
    }

    public async Task<IReadOnlyList<FoundDifference>> InspectRecords(IEnumerable<string> ids, CancellationToken cancellation)
    {
        var found = new List<FoundDifference>();
        foreach (var part in ids.Chunk(PageSize.Records))
        {
            var left = (await step.Left.Records.ReadByIds(part, cancellation)).ToDictionary(record => record.Id);
            var right = (await step.Right.Records.ReadByIds(part, cancellation)).ToDictionary(record => record.Id);
            found.AddRange(part.SelectMany(id => Compare(id, left.GetValueOrDefault(id), right.GetValueOrDefault(id))));
        }
        return found;
    }

    private static async Task<IReadOnlyDictionary<string, SourceRecord>> ReadSameRecords(ChainLink link, IReadOnlyList<SourceRecord> page, CancellationToken cancellation) =>
        (await link.Records.ReadByIds(page.Select(record => record.Id).ToList(), cancellation)).ToDictionary(record => record.Id);

    private async IAsyncEnumerable<IReadOnlyList<SourceRecord>> ReadPages(string name, IRecordSource source, [EnumeratorCancellation] CancellationToken cancellation)
    {
        var range = KeyRange.Everything;
        listed[name] = 0;
        while (await source.ReadNext(range, PageSize, cancellation) is { Count: > 0 } page)
        {
            listed[name] += page.Count;
            yield return page;
            range = range with { AfterId = page[^1].Position };
        }
    }

    private IEnumerable<FoundDifference> Compare(string id, SourceRecord? left, SourceRecord? right)
    {
        if (left is null && right is null) return [];
        if ((left?.Problem ?? right?.Problem) is not null) return [new FoundDifference(step.Name, id, FoundDifference.WholeRecord, left?.Problem is null ? PatternDetector.TwiceOnRight : PatternDetector.TwiceOnLeft, Describe(left), Describe(right))];
        if (right is null) return [new FoundDifference(step.Name, id, FoundDifference.WholeRecord, PatternDetector.MissingOnRight, Describe(left), Describe(right))];
        if (left is null) return [new FoundDifference(step.Name, id, FoundDifference.WholeRecord, PatternDetector.MissingOnLeft, Describe(left), Describe(right))];
        var (leftFields, rightFields) = (step.Left.ToCommon(left), step.Right.ToCommon(right));
        return leftFields.Concat(rightFields).Select(field => field.Key).Distinct()
            .Select(name => (Name: name, Left: leftFields[name], Right: rightFields[name]))
            .Where(field => ValueMeaning.Differs(field.Left, field.Right))
            .Select(field => new FoundDifference(step.Name, id, field.Name, PatternDetector.Describe(field.Left, field.Right), ValueMeaning.Show(field.Left), ValueMeaning.Show(field.Right)));
    }

    private static string Describe(SourceRecord? record) => record is null ? "not there" : record.Problem ?? "there";
}
