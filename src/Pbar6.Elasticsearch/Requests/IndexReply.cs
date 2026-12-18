using Pbar6.Core.Records.Writing;

namespace Pbar6.Elasticsearch.Requests;

public sealed record IndexReply(string Index, WriteReply Reply);
