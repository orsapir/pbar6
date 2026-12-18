namespace Pbar6.Laptop.ElasticsearchStandIn.Documents;

public sealed record StandInDocument(JsonObject Source, long SequenceNumber);
