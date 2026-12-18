using Pbar6.Elasticsearch.Requests;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.DataSources.Types;

public sealed class ElasticsearchType : IDataSourceTypeOf<ElasticsearchClient>
{
    public string Name => "elasticsearch";

    public string Description => "Elasticsearch 7.0 or newer. 'connection' is the address, such as http://search:9200";

    public ElasticsearchClient Connect(string name, DataSourceSettings settings) => new(HttpConnection.Create(settings));

    public async Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation)
    {
        var features = await Connect(name, settings).ReadFeatures(cancellation);
        return new ServerDescription(features.Product, features.Version.ToString(), features.IsSupported, features.IsSupported ? null : "pbar6 needs Elasticsearch 7.0 or newer, because older ones want a type in every request");
    }
}
