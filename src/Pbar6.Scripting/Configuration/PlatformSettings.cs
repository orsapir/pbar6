using System.ComponentModel;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Data.Topics;

namespace Pbar6.Scripting.Configuration;

public sealed record PlatformSettings
{
    [Description("True for production. Simulations are refused, and a full run needs a small run first")]
    public bool IsProduction { get; init; }

    [Description("Name of the data source that holds the task tables of pbar6. They never go into other tables or indices")]
    public required string TaskStorage { get; init; }

    [Description("Every database, search cluster, API or file folder that scripts can use, by name")]
    public required IReadOnlyDictionary<string, DataSourceSettings> DataSources { get; init; }

    [Description("Elasticsearch indices by the name that scripts use")]
    public IReadOnlyDictionary<string, IndexSettings> Indices { get; init; } = new Dictionary<string, IndexSettings>();

    [Description("Kafka topics by the name that scripts use")]
    public IReadOnlyDictionary<string, TopicSettings> Topics { get; init; } = new Dictionary<string, TopicSettings>();

    [Description("A table and its index under one name, for scripts that change both with Reflow.Table")]
    public IReadOnlyDictionary<string, DatasetSettings> Datasets { get; init; } = new Dictionary<string, DatasetSettings>();

    [Description("How fast and how careful runs work")]
    public ExecutionConfiguration Execution { get; init; } = new();

    [Description("What pbar6 writes to its log")]
    public LoggingSettings Logging { get; init; } = new();

    [Description("Where 'pbar deploy' starts the scripts of this place")]
    public OpenShiftSettings? OpenShift { get; init; }

    [Description("Login for Grafana, when runs follow the load of a database")]
    public GrafanaSettings? Grafana { get; init; }

    public DataSourceSettings FindDataSource(string name) => Find(DataSources, name, "data source");

    public DatasetSettings FindDataset(string name) => Find(Datasets, name, "dataset");

    public IndexSettings FindIndex(string name) => Find(Indices, name, "index");

    public TopicSettings FindTopic(string name) => Find(Topics, name, "topic");

    private static T Find<T>(IReadOnlyDictionary<string, T> entries, string name, string kind) =>
        entries.TryGetValue(name, out var entry)
            ? entry
            : throw new UserDecisionNeededException($"The settings have no {kind} '{name}'. They have: {string.Join(", ", entries.Keys)}.");
}
