using System.Net;
using Microsoft.Extensions.Logging;
using Pbar6.Laptop;
using Pbar6.LaptopServer.Playgrounds;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.TestData.Apis;
using Pbar6.TestData.Orders;
using Pbar6.TestData.Topics;

namespace Pbar6.LaptopServer;

public sealed class ServeCommand(IPlayground playground, CommandArguments arguments, ICommandOutput output, ILoggerFactory loggers) : INamedCommand
{
    private const int ApiPort = 9202;
    private const int Seed = 7;
    private const int ArchiveShare = 10;
    private const int DefaultOrderCount = 100_000;
    private const string ReindexPath = "/playground/reindex";
    private const string OrderTopic = "orders.events";
    private const int MostEvents = 2_000;
    private const string LosePath = "/playground/lose";

    public static string Name => "serve";

    public static string Description => "Fills databases with made-up orders and answers until it is stopped";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var orderCount = arguments.FindWord(0) is { } text ? int.Parse(text) : DefaultOrderCount;
        var indices = await Fill("orders", "", orderCount, Seed, cancellation);
        await Fill("archive", "archive-", Math.Max(1, orderCount / ArchiveShare), Seed + 1, cancellation);

        var orderEvents = await playground.CreateEmptyTopic(OrderTopic);
        await OrderEvents.Send(orderEvents.Address, orderEvents.Topic, MadeUpData.CreateOrders(Math.Min(orderCount, MostEvents), Seed));

        using var apis = new LocalHttpServer(ApiPort, (path, body) => Answer(indices, path, body));
        apis.Start();
        output.Show($"READY: {orderCount:N0} made-up orders of twelve months, and an archive with a tenth of that, are in {playground.Description}. Two made-up APIs listen on port {ApiPort}. Press Ctrl+C to stop.");
        await Task.Delay(Timeout.Infinite, cancellation).ContinueWith(_ => { }, TaskScheduler.Default);
        return ExitCode.Success;
    }

    private async Task<AgingIndices> Fill(string databaseName, string indexPrefix, int orderCount, int seed, CancellationToken cancellation)
    {
        var orders = AgingIndices.SpreadOverMonths(MadeUpData.CreateOrders(orderCount, seed).ToList());
        var database = await playground.CreateEmptyDatabase(databaseName);
        await new OrderTables(database, database).CreateAndFill(orders, cancellation);
        var indices = new AgingIndices(await playground.CreateEmptyIndex(indexPrefix), loggers.CreateLogger<AgingIndices>());
        await indices.Fill(orders);
        return indices;
    }

    private static (HttpStatusCode, JsonObject?) Answer(AgingIndices indices, string path, string body)
    {
        if (path == ReindexPath) return Start(indices.PlayReindexJob);
        if (path == LosePath) return Start(indices.LoseDocuments);
        if (body.Length == 0) return (HttpStatusCode.OK, null);
        var answer = MadeUpApis.Answer(path, (JsonObject)JsonNode.Parse(body)!);
        return (answer.Status, answer.Body);
    }

    private static (HttpStatusCode, JsonObject?) Start(Func<Task> work)
    {
        _ = Task.Run(work);
        return (HttpStatusCode.Accepted, new JsonObject { ["started"] = true });
    }
}
