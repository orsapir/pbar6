using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Reindexing;

namespace Pbar6.Scripting.Configuration.Loading;

public static class SettingsValidator
{
    private const string VersionPlaceholder = "{version}";

    public static void EnsureConsistent(PlatformSettings settings)
    {
        var problems = FindProblems(settings).ToList();
        if (problems.Count > 0) throw new UserDecisionNeededException($"The settings do not fit together:\n  {string.Join("\n  ", problems)}");
    }

    private static IEnumerable<string> FindProblems(PlatformSettings settings)
    {
        if (!settings.DataSources.ContainsKey(settings.TaskStorage)) yield return $"taskStorage names the data source '{settings.TaskStorage}', which does not exist";
        foreach (var (name, index) in settings.Indices)
        {
            if (!settings.DataSources.ContainsKey(index.DataSource)) yield return $"the index '{name}' names the data source '{index.DataSource}', which does not exist";
            if (index.RenamedFields.Count > 0 && index.NamePattern?.Contains(VersionPlaceholder) != true) yield return $"the index '{name}' has renamedFields, so it needs a namePattern with {VersionPlaceholder}";
            if (index.NamePattern is { } pattern && !new IndexNamePattern(pattern).Wildcard.Contains('*')) yield return $"the namePattern of the index '{name}' has no placeholder, such as {VersionPlaceholder}";
        }
        foreach (var (name, dataset) in settings.Datasets)
        {
            if (!settings.DataSources.ContainsKey(dataset.DataSource)) yield return $"the dataset '{name}' names the data source '{dataset.DataSource}', which does not exist";
            if (dataset.Index is { } index && !settings.Indices.ContainsKey(index)) yield return $"the dataset '{name}' names the index '{index}', which does not exist";
        }
        if (settings.DataSources.Values.Any(source => source.Load is not null) && settings.Execution.MaxRecordsPerSecond is null)
            yield return "a data source has 'load', so execution needs maxRecordsPerSecond as the highest speed";
    }
}
