using Pbar6.Core.Databases.Targets;
using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Targets;

public sealed class SourceIndexTarget(string name, ElasticsearchIndex index, ITargetValueFormat valueFormat) : ElasticsearchTarget(name, index, valueFormat), ISourceBoundTarget;
