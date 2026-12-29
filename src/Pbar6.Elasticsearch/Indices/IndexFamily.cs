namespace Pbar6.Elasticsearch.Indices;

public sealed record IndexFamily(IReadOnlyList<string> Readable, IReadOnlyDictionary<string, string> NextByCurrent, IReadOnlyList<string> Replaced, IReadOnlyList<string> Others)
{
    private IEnumerable<string> Hidden => NextByCurrent.Values.Concat(Replaced).Concat(Others);

    public bool HasSameIndices(IndexFamily other) => Readable.SequenceEqual(other.Readable) && Hidden.ToHashSet().SetEquals(other.Hidden);
}
