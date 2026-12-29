using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Data.Topics;
using Pbar6.Scripting.DataSources;
using Pbar6.Sql.Access;

namespace Pbar6.Scripting.Assembling;

public sealed class PlatformConnections(PlatformSettings settings, SourceNames names, DataSourceCatalog dataSources, CalculatedNameParts calculatedParts)
{
    public bool IsProduction => settings.IsProduction;

    public string TaskStorage => settings.TaskStorage;

    public SqlDatabase ConnectTaskStorage() => dataSources.ConnectExactly<SqlDatabase>(settings.TaskStorage);

    public TConnection Connect<TConnection>(string dataSource) where TConnection : class => dataSources.Connect<TConnection>(dataSource);

    public void EnsureMayWrite(string dataSource)
    {
        var name = names.Resolve(dataSource);
        if (settings.FindDataSource(name).ReadOnly) throw new UserDecisionNeededException($"The script writes to the data source '{name}', but the settings of this place say that it is only read there ('readOnly'). Is the direction of the script right?");
    }

    public DatasetSettings FindDataset(string name) => settings.FindDataset(names.Resolve(name));

    public IndexSettings FindIndex(string name) => settings.FindIndex(names.Resolve(name));

    public TopicSettings FindTopic(string name) => settings.FindTopic(names.Resolve(name));

    public ElasticsearchIndex ConnectIndex(string name)
    {
        var index = FindIndex(name);
        var client = Connect<ElasticsearchClient>(index.DataSource);
        var naming = index.DescribeNaming();
        var schemas = new IndexSchemas(naming, index.Schemas);
        var family = new IndexFamilyReader(client, index.ReadAlias, naming);
        IWriteFollower follower = index.WriteBothDuringReindex && naming.IsKnown ? new NextIndexFollower(new CurrentDocumentCopier(client, family, schemas), schemas) : new NoFollower();
        return new ElasticsearchIndex(client, index.ReadAlias, family, schemas, follower, ConnectPlaces(name, index, naming, client));
    }

    public DocumentHomeFinder? ConnectHomes(string name)
    {
        var index = FindIndex(name);
        return index.DecidesPlaceByDocument ? new DocumentHomeFinder(index.DescribeNaming(), index.DateField, calculatedParts, TimeProvider.System) : null;
    }

    private IPlaceFinder ConnectPlaces(string name, IndexSettings index, IndexNaming naming, ElasticsearchClient client) =>
        index.IndexForNewRecords is null && ConnectHomes(name) is { } homes
            ? new PlaceByDocument(naming, homes, index.ReadAlias)
            : new SamePlaceForAll(client, index.ReadAlias, index.IndexForNewRecords);
}
