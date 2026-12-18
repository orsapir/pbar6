using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Reindexing;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Scripting.Assembling;

public sealed class PlatformConnections(PlatformSettings settings, SourceNames names, DataSourceCatalog dataSources)
{
    public TConnection Connect<TConnection>(string dataSource) where TConnection : class => dataSources.Connect<TConnection>(dataSource);

    public DatasetSettings FindDataset(string name) => settings.FindDataset(names.Resolve(name));

    public IndexSettings FindIndex(string name) => settings.FindIndex(names.Resolve(name));

    public ElasticsearchIndex ConnectIndex(string name)
    {
        var index = FindIndex(name);
        var client = Connect<ElasticsearchClient>(index.DataSource);
        var pattern = index.NamePattern is null ? null : new IndexNamePattern(index.NamePattern);
        var schemas = new IndexSchemas(pattern, index.RenamedFields);
        IWriteFollower follower = index.WriteBothDuringReindex && pattern is not null ? new NextIndexFollower(new CurrentDocumentCopier(client, schemas)) : new NoFollower();
        return new ElasticsearchIndex(client, index.ReadAlias, new IndexFamilyReader(client, index.ReadAlias, pattern, index.IndexForNewRecords), schemas, follower);
    }
}
