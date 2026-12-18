using System.Collections.Concurrent;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.DataSources;

public sealed class SourceNames(IReadOnlyDictionary<string, string> replacements)
{
    private readonly ConcurrentDictionary<string, bool> asked = [];

    public static SourceNames AsWritten { get; } = new(new Dictionary<string, string>());

    public string Resolve(string name)
    {
        asked[name] = true;
        return replacements.GetValueOrDefault(name, name);
    }

    public void EnsureAllUsed()
    {
        var unused = replacements.Keys.Where(name => !asked.ContainsKey(name)).ToList();
        if (unused.Count > 0) throw new UserDecisionNeededException($"This script does not use {string.Join(", ", unused)}, so it can't be replaced. It uses {string.Join(", ", asked.Keys.Order(StringComparer.Ordinal))}.");
    }
}
