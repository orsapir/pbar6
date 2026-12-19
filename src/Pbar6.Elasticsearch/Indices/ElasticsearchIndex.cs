using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Indices;

public sealed record ElasticsearchIndex(ElasticsearchClient Client, string ReadAlias, IndexFamilyReader Family, IndexSchemas Schemas, IWriteFollower Follower, IPlaceFinder Places);
