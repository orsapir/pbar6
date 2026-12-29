using Pbar6.Core.Values;

namespace Pbar6.Laptop.ElasticsearchStandIn.Documents;

public sealed class DocumentStore
{
    private readonly Lock synchronization = new();
    private readonly SortedDictionary<string, Dictionary<string, StandInDocument>> indices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> indicesByAlias = [];
    private readonly Dictionary<string, StandInMapping> mappings = [];
    private readonly HashSet<string> readOnly = [];
    private long lastSequenceNumber;

    public void CreateIndex(string index, string? alias)
    {
        lock (synchronization)
        {
            indices.TryAdd(index, []);
            if (alias is null) return;
            if (!indicesByAlias.TryGetValue(alias, out var members)) indicesByAlias[alias] = members = [];
            members.Add(index);
        }
    }

    public void CreateIndexIfMissing(string index)
    {
        lock (synchronization) indices.TryAdd(index, []);
    }

    public void SwitchAlias(string alias, string oldIndex, string newIndex)
    {
        lock (synchronization)
        {
            indicesByAlias[alias].Remove(oldIndex);
            indicesByAlias[alias].Add(newIndex);
        }
    }

    public void DeleteIndex(string index)
    {
        lock (synchronization)
        {
            indices.Remove(index);
            mappings.Remove(index);
            foreach (var members in indicesByAlias.Values) members.Remove(index);
        }
    }

    public IReadOnlyList<string> FindIndices(string aliasOrIndex)
    {
        lock (synchronization) return indicesByAlias.TryGetValue(aliasOrIndex, out var members) ? [.. members] : indices.ContainsKey(aliasOrIndex) ? [aliasOrIndex] : [];
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> FindAliasesOf(string wildcard)
    {
        lock (synchronization)
            return indices.Keys
                .Where(index => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(wildcard, index))
                .ToDictionary(index => index, index => (IReadOnlyList<string>)indicesByAlias.Where(alias => alias.Value.Contains(index)).Select(alias => alias.Key).ToList());
    }

    public void AllowWriting(string index, bool isAllowed)
    {
        lock (synchronization)
            if (isAllowed) readOnly.Remove(index);
            else readOnly.Add(index);
    }

    public bool IsReadOnly(string index)
    {
        lock (synchronization) return readOnly.Contains(index);
    }

    public JsonObject DescribeMapping(string index)
    {
        lock (synchronization) return FindMapping(index).Describe();
    }

    public void DeclareMapping(string index, JsonObject declared)
    {
        lock (synchronization) FindMapping(index).Declare(declared);
    }

    public StandInDocument? Find(string index, string id)
    {
        lock (synchronization) return indices.GetValueOrDefault(index)?.GetValueOrDefault(id);
    }

    public IReadOnlyDictionary<string, JsonObject> ReadAll(string index)
    {
        lock (synchronization) return indices[index].ToDictionary(document => document.Key, document => (JsonObject)document.Value.Source.DeepClone());
    }

    public IReadOnlyList<(string Id, StandInDocument Document)> ReadAllWithPosition(string index)
    {
        lock (synchronization) return indices.TryGetValue(index, out var stored) ? stored.Select(document => (document.Key, document.Value)).ToList() : [];
    }

    public void Put(string index, string id, JsonObject source)
    {
        lock (synchronization) Store(index, id, source);
    }

    public bool TryCreate(string index, string id, JsonObject source)
    {
        lock (synchronization)
        {
            if (indices[index].ContainsKey(id)) return false;
            Store(index, id, source);
            return true;
        }
    }

    public bool TryReplace(string index, string id, long? expectedSequenceNumber, Func<JsonObject, JsonObject> change)
    {
        lock (synchronization)
        {
            if (!indices[index].TryGetValue(id, out var current) || !Matches(current, expectedSequenceNumber)) return false;
            var changed = change((JsonObject)current.Source.DeepClone());
            if (!JsonValues.AreSame(current.Source, changed)) Store(index, id, changed);
            return true;
        }
    }

    public bool TryRemove(string index, string id, long? expectedSequenceNumber)
    {
        lock (synchronization) return indices.TryGetValue(index, out var stored) && stored.TryGetValue(id, out var current) && Matches(current, expectedSequenceNumber) && stored.Remove(id);
    }

    private static bool Matches(StandInDocument current, long? expectedSequenceNumber) => expectedSequenceNumber is null || current.SequenceNumber == expectedSequenceNumber;

    private void Store(string index, string id, JsonObject source)
    {
        indices[index][id] = new StandInDocument((JsonObject)source.DeepClone(), ++lastSequenceNumber);
        FindMapping(index).Learn(source);
    }

    private StandInMapping FindMapping(string index)
    {
        if (!mappings.TryGetValue(index, out var mapping)) mappings[index] = mapping = new StandInMapping();
        return mapping;
    }
}
