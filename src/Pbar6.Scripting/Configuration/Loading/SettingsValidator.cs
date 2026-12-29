using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Scripting.Configuration.Loading;

public static class SettingsValidator
{
    public static void EnsureConsistent(PlatformSettings settings)
    {
        var problems = FindProblems(settings).ToList();
        if (problems.Count > 0) throw new UserDecisionNeededException($"The settings do not fit together:\n  {string.Join("\n  ", problems)}");
    }

    private static IEnumerable<string> FindProblems(PlatformSettings settings)
    {
        if (!settings.DataSources.ContainsKey(settings.TaskStorage)) yield return $"taskStorage names the data source '{settings.TaskStorage}', which does not exist";
        else if (settings.DataSources[settings.TaskStorage].ReadOnly) yield return $"taskStorage names the data source '{settings.TaskStorage}', which is 'readOnly', but pbar6 writes its own tables there";
        var calculatedNames = new CalculatedNameParts(Modules.FindAll<ICalculatedNamePart>()).Names.ToList();
        foreach (var (name, index) in settings.Indices)
        {
            if (!settings.DataSources.ContainsKey(index.DataSource)) yield return $"the index '{name}' names the data source '{index.DataSource}', which does not exist";
            foreach (var problem in FindProblemsInNames(index, calculatedNames)) yield return $"the index '{name}' {problem}";
        }
        foreach (var (name, dataset) in settings.Datasets)
        {
            if (!settings.DataSources.ContainsKey(dataset.DataSource)) yield return $"the dataset '{name}' names the data source '{dataset.DataSource}', which does not exist";
            if (dataset.Index is { } index && !settings.Indices.ContainsKey(index)) yield return $"the dataset '{name}' names the index '{index}', which does not exist";
        }
        foreach (var (name, topic) in settings.Topics)
        {
            if (!settings.DataSources.ContainsKey(topic.DataSource)) yield return $"the topic '{name}' names the data source '{topic.DataSource}', which does not exist";
            if (topic.Store is { } store && !settings.DataSources.ContainsKey(store.DataSource)) yield return $"the store of the topic '{name}' names the data source '{store.DataSource}', which does not exist";
            if (topic.Consumers.Count > 0 && settings.Execution.MaxRecordsPerSecond is null) yield return $"the topic '{name}' has 'consumers', so execution needs maxRecordsPerSecond as the highest speed";
        }
        if (settings.IsProduction && settings.Execution.MaxRecordsPerSecond is null)
            yield return "this place is production, so execution needs maxRecordsPerSecond: how many records per second its databases can take besides their own work. Begin with 2000";
        if (settings.DataSources.Values.Any(source => source.Load is not null) && settings.Execution.MaxRecordsPerSecond is null)
            yield return "a data source has 'load', so execution needs maxRecordsPerSecond as the highest speed";
    }

    private static IEnumerable<string> FindProblemsInNames(IndexSettings index, IReadOnlyList<string> calculatedNames)
    {
        var patterns = index.Names.Select(name => new IndexNamePattern(name.Pattern)).ToList();
        foreach (var unknown in patterns.SelectMany(pattern => pattern.CalculatedParts).Distinct().Except(calculatedNames)) yield return $"has {{{unknown}()}} in a name, but no class calculates it. There are: {string.Join(", ", calculatedNames.Select(name => $"{name}()"))}. They are in src/Pbar6.IndexNames";
        if (index.Schemas.Count > 0 && !patterns.Any(pattern => pattern.HasVersion)) yield return "has 'schemas', so one of its 'names' needs {version}";
        if (patterns.Any(pattern => !pattern.HasPlaceholders)) yield return "has a name without a placeholder, such as {version}";
        if (index.DateField is null && index.Names.Any(name => (name.LastMonths ?? name.LastDays) is not null)) yield return "has 'lastMonths' or 'lastDays', so it needs a 'dateField'";
        if (index.Names.Any(name => name.LastMonths is not null && name.LastDays is not null)) yield return "has a name with 'lastMonths' and 'lastDays'. Keep one of them";
        if (index.DateField is null && patterns.Any(pattern => pattern.NeedsTime && pattern.DependsOnDocument)) yield return "has a time and a value of the document in a name, so it needs a 'dateField'";
        if (index.DateField is not null && index.Names.SkipLast(1).Any(name => (name.LastMonths ?? name.LastDays) is null)) yield return "has a name without 'lastMonths' or 'lastDays' before the last one, so the names after it are never used";
    }
}
