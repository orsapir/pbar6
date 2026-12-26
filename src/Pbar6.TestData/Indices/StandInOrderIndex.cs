using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.TestData.Orders;

namespace Pbar6.TestData.Indices;

public sealed class StandInOrderIndex(DocumentStore documents, string prefix = "") : IOrderIndex
{
    private const int DocumentsPerStep = 25;

    public string ReadAlias => prefix + "read-orders";

    public string MainIndex => prefix + "orders-v4-2026-q4";

    public string OlderIndex => prefix + "orders-v4-2026-q3";

    public string NextIndex => prefix + "orders-v5-2026-q4";

    public string NamePattern => prefix + "orders-{version}-{yyyy}-q{quarter}";

    public string NameMonth(string version, int year, int month) => $"{prefix}orders-{version}-{year}-{month:00}";

    public string NameKind(string version, string kind, int year) => $"{prefix}orders-{version}-{kind}-{year}";

    public Task CreateIndex(string index) => Do(() => documents.CreateIndex(index, ReadAlias));

    public Task CreateIndexWithoutAlias(string index) => Do(() => documents.CreateIndex(index, null));

    public Task Fill(string index, IEnumerable<Order> orders) => Do(() =>
    {
        foreach (var order in orders) documents.Put(index, order.OrderId.ToString(), OrderDocuments.ToOldDocument(order));
    });

    public Task Put(string index, string id, JsonObject document) => Do(() => documents.Put(index, id, document));

    public Task Remove(string id) => RemoveFrom(MainIndex, id);

    public Task RemoveFrom(string index, string id) => Do(() => documents.TryRemove(index, id, null));

    public Task Refresh() => Task.CompletedTask;

    public Task<IReadOnlyDictionary<string, JsonObject>> ReadAll(string index) => Task.FromResult(documents.ReadAll(index));

    public Task<long> Count(string index) => Task.FromResult((long)documents.ReadAll(index).Count);

    public async Task CopyAll(string oldIndex, string newIndex)
    {
        foreach (var part in documents.ReadAll(oldIndex).Chunk(DocumentsPerStep))
        {
            await Task.Delay(1);
            foreach (var (id, document) in part) documents.Put(newIndex, id, NewSchema.Convert(document));
        }
    }

    public Task SwitchAlias(string oldIndex, string newIndex) => Do(() => documents.SwitchAlias(ReadAlias, oldIndex, newIndex));

    public Task DeleteIndex(string index) => Do(() => documents.DeleteIndex(index));

    public Task AllowWriting(string index, bool isAllowed) => Do(() => documents.AllowWriting(index, isAllowed));

    public Task RefuseNewFields(string index) => Do(() =>
    {
        var mapping = documents.DescribeMapping(index);
        mapping["dynamic"] = "strict";
        documents.DeclareMapping(index, mapping);
    });

    private static Task Do(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}
