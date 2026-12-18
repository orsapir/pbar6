using Microsoft.Extensions.Logging;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;

namespace Pbar6.LaptopServer.Playgrounds;

public sealed class MonthlyIndices(IOrderIndex index, ILogger<MonthlyIndices> logger)
{
    private const string OldVersion = "v4";
    private const int Year = 2026;

    private static readonly int[] Months = [10, 11, 12];

    private string LastIndex => index.NameMonth(OldVersion, Year, Months[^1]);

    private string NewIndex => index.NameMonth(NewSchema.Version, Year, Months[^1]);

    public static IReadOnlyList<Order> SpreadOverMonths(IReadOnlyList<Order> orders)
    {
        var start = new DateTime(Year, Months[0], 1, 0, 0, 0, DateTimeKind.Utc);
        var distance = (start.AddMonths(Months.Length) - start) / orders.Count;
        return orders.Select((order, position) => order with { CreatedAt = new DateTime((start + distance * position).Ticks / TimeSpan.TicksPerMillisecond * TimeSpan.TicksPerMillisecond, DateTimeKind.Utc) }).ToList();
    }

    public async Task Fill(IReadOnlyList<Order> orders)
    {
        foreach (var month in Months)
        {
            var name = index.NameMonth(OldVersion, Year, month);
            await index.CreateIndex(name);
            await index.Fill(name, orders.Where(order => order.CreatedAt.Month == month));
        }
    }

    public async Task PlayReindexJob()
    {
        logger.LogInformation("Reindex job: copying {OldIndex} to {NewIndex}", LastIndex, NewIndex);
        await new ReindexJob(index).Run(LastIndex, NewIndex, () => Task.CompletedTask);
        logger.LogInformation("Reindex job: {NewIndex} is readable and {OldIndex} is deleted", NewIndex, LastIndex);
    }
}
