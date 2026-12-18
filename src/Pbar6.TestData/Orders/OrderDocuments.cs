using Pbar6.Elasticsearch.Documents;

namespace Pbar6.TestData.Orders;

public static class OrderDocuments
{
    private static readonly string[] FieldsAddedLater = ["country", "risk"];

    public static JsonObject ToDocument(Order order) => (JsonObject)JsonSerializer.SerializeToNode(order, ElasticsearchValueFormat.Default.SerializerOptions)!;

    public static JsonObject ToOldDocument(Order order)
    {
        var document = ToDocument(order);
        foreach (var field in FieldsAddedLater) document.Remove(field);
        return document;
    }
}
