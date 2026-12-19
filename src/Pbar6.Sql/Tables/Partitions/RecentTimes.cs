using System.Collections.Concurrent;

namespace Pbar6.Sql.Tables.Partitions;

public sealed class RecentTimes
{
    private const int MostInOneGeneration = 200_000;

    private volatile ConcurrentDictionary<string, long> newer = new();
    private volatile ConcurrentDictionary<string, long> older = new();

    public void Remember(string id, long minute)
    {
        newer[id] = minute;
        if (newer.Count <= MostInOneGeneration) return;
        older = newer;
        newer = new ConcurrentDictionary<string, long>();
    }

    public long? Find(string id) => newer.TryGetValue(id, out var minute) || older.TryGetValue(id, out minute) ? minute : null;
}
