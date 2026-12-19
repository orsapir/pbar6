using Microsoft.Extensions.Logging;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;

namespace Pbar6.LaptopServer.Playgrounds;

public sealed class AgingIndices(IOrderIndex index, Func<Order, string> groupOfOldOrders, ILogger<AgingIndices> logger)
{
    private const int MonthsWithOrders = 12;
    private const int MonthsWithOwnIndex = 3;
    private const int OneLostOf = 100;

    private static readonly DateTime Now = DateTime.UtcNow;

    private readonly Dictionary<string, string> indexByLostOrder = [];

    private static DateTime ThisMonth => new(Now.Year, Now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

    private string LastIndex => index.NameMonth(NewSchema.OldVersion, Now.Year, Now.Month);

    private string NewIndex => index.NameMonth(NewSchema.Version, Now.Year, Now.Month);

    public static IReadOnlyList<Order> SpreadOverMonths(IReadOnlyList<Order> orders)
    {
        var start = ThisMonth.AddMonths(1 - MonthsWithOrders);
        var distance = (Now - start) / orders.Count;
        return orders.Select((order, position) => order with { CreatedAt = new DateTime((start + distance * position).Ticks / TimeSpan.TicksPerMillisecond * TimeSpan.TicksPerMillisecond, DateTimeKind.Utc) }).ToList();
    }

    public async Task Fill(IReadOnlyList<Order> orders)
    {
        foreach (var group in orders.GroupBy(FindIndex))
        {
            await index.CreateIndex(group.Key);
            await index.Fill(group.Key, group);
            foreach (var order in group.Where(order => order.OrderId / 10 % OneLostOf == 0)) indexByLostOrder[order.OrderId.ToString()] = group.Key;
        }
    }

    public async Task LoseDocuments()
    {
        foreach (var (id, lostFrom) in indexByLostOrder) await index.RemoveFrom(lostFrom, id);
        logger.LogInformation("{Count} documents are lost. The tables still have them", indexByLostOrder.Count);
    }

    public async Task PlayReindexJob()
    {
        logger.LogInformation("Reindex job: copying {OldIndex} to {NewIndex}", LastIndex, NewIndex);
        await new ReindexJob(index).Run(LastIndex, NewIndex, () => Task.CompletedTask);
        logger.LogInformation("Reindex job: {NewIndex} is readable and {OldIndex} is deleted", NewIndex, LastIndex);
    }

    private string FindIndex(Order order) => order.CreatedAt >= ThisMonth.AddMonths(1 - MonthsWithOwnIndex)
        ? index.NameMonth(NewSchema.OldVersion, order.CreatedAt.Year, order.CreatedAt.Month)
        : index.NameKind(NewSchema.OldVersion, groupOfOldOrders(order), order.CreatedAt.Year);
}
