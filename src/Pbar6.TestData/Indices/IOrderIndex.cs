using Pbar6.TestData.Orders;

namespace Pbar6.TestData.Indices;

public interface IOrderIndex
{
    string ReadAlias { get; }

    string MainIndex { get; }

    string OlderIndex { get; }

    string NextIndex { get; }

    string NamePattern { get; }

    string NameMonth(string version, int year, int month);

    string NameKind(string version, string kind, int year);

    Task CreateIndex(string index);

    Task CreateIndexWithoutAlias(string index);

    Task Fill(string index, IEnumerable<Order> orders);

    Task Put(string index, string id, JsonObject document);

    Task Remove(string id);

    Task RemoveFrom(string index, string id);

    Task Refresh();

    Task<IReadOnlyDictionary<string, JsonObject>> ReadAll(string index);

    Task<long> Count(string index);

    Task CopyAll(string oldIndex, string newIndex);

    Task SwitchAlias(string oldIndex, string newIndex);

    Task DeleteIndex(string index);

    Task AllowWriting(string index, bool isAllowed);

    Task RefuseNewFields(string index);
}
