namespace Pbar6.Elasticsearch.Documents;

public sealed record IndexPosition(string Index, long SequenceNumber, long PrimaryTerm);
