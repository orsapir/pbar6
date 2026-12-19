namespace Pbar6.Laptop.Simulation.Memory;

public sealed class MemoryRecords
{
    private readonly Lock synchronization = new();
    private readonly List<string> order;
    private readonly Dictionary<string, (JsonObject Fields, long Version)> records;
    private long lastVersion;

    public MemoryRecords(IEnumerable<(string Id, JsonObject Fields)> initial)
    {
        records = initial.ToDictionary(record => record.Id, record => ((JsonObject)record.Fields.DeepClone(), 0L));
        order = [.. records.Keys];
    }

    public IReadOnlyList<string> Ids
    {
        get { lock (synchronization) return order.Where(records.ContainsKey).ToList(); }
    }

    public (JsonObject Fields, long Version)? Find(string id)
    {
        lock (synchronization) return records.TryGetValue(id, out var record) ? ((JsonObject)record.Fields.DeepClone(), record.Version) : null;
    }

    public bool TryPut(string id, JsonObject fields, long? expectedVersion)
    {
        lock (synchronization)
        {
            if (!HasVersion(id, expectedVersion)) return false;
            if (!records.ContainsKey(id) && !order.Contains(id)) order.Add(id);
            records[id] = ((JsonObject)fields.DeepClone(), ++lastVersion);
            return true;
        }
    }

    public void Put(string id, JsonObject fields)
    {
        lock (synchronization) TryPut(id, fields, records.TryGetValue(id, out var record) ? record.Version : null);
    }

    public bool TryRemove(string id, long expectedVersion)
    {
        lock (synchronization) return HasVersion(id, expectedVersion) && records.Remove(id);
    }

    public void Remove(string id)
    {
        lock (synchronization) records.Remove(id);
    }

    public int FindPosition(string id)
    {
        lock (synchronization) return order.IndexOf(id);
    }

    private bool HasVersion(string id, long? expectedVersion) => records.TryGetValue(id, out var record) ? record.Version == expectedVersion : expectedVersion is null;
}
