using Confluent.Kafka;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.Kafka.Topics.Partitioning;
using Pbar6.Scripting;
using Pbar6.TestData.Orders;
using Pbar6.TestData.Topics;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;
using Pbar6.Tests.World.Topics;

namespace Pbar6.Tests.Suites.Topics;

public static class SendingTests
{
    private const int OrderCount = 150;
    private const int DyingRuns = 5;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("every record is sent once to the topic, in the partition of its key", EveryRecordIsSent),
        new($"{DyingRuns} runs with dying processes lose no message", DyingProcessesLoseNothing),
        new("a record that changed after it was sent is sent again", ChangedRecordIsSentAgain),
        new("a time in milliseconds is refused when the topic has times as text", OtherFormatIsRefused),
        new("a message that is too large is put aside and the others are sent", LargeMessageIsPutAside),
        new("the way to choose a partition is found in the messages of the topic", PartitionerIsFound),
        new("a wrong way to choose a partition is refused", WrongPartitionerIsRefused),
        new("a topic that does not exist is refused", MissingTopicIsRefused),
    ];

    private static async Task EveryRecordIsSent()
    {
        await using var world = await TopicWorld.Create(OrderCount, []);
        await OrderEvents.SendBodies(world.Address, world.Topic, Enumerable.Range(1, 40).Select(number => ($"old-{number}", (string?)"""{"orderId":1,"customerId":1,"country":"DE","kind":"web","amount":1.5,"createdAt":"2026-01-01T00:00:00.000Z"}""")));
        Expect.Equal(RunState.Passed, (await world.Run(world.CreateScript(TopicWorld.SendEvents()))).State, "state");
        var sent = (await world.ReadAll()).Where(message => !message.Key.StartsWith("old-", StringComparison.Ordinal)).ToList();
        Expect.Equal(OrderCount, sent.Count, "messages");
        ExpectNewestOrders(world, sent);
        Expect.That(sent.All(message => KeyHashes.FindMurmur2Partition(message.Key, 4) == message.Partition), "each key in the partition that Java would choose");
    }

    private static async Task DyingProcessesLoseNothing()
    {
        for (var seed = 1; seed <= DyingRuns; seed++)
        {
            await using var world = await TopicWorld.Create(OrderCount);
            var script = world.CreateScript(TopicWorld.SendEvents());
            var random = new Random(seed);
            var settings = TestWorld.QuickSettings with { Lease = TimeSpan.FromMilliseconds(400) };
            for (var death = 0; death < 4; death++)
            {
                try { await world.Run(script, new UnreliableProcess(random, 0.02, 0, TimeSpan.Zero), settings); }
                catch (ProcessDiedException) { }
            }
            Expect.Equal(RunState.Passed, (await world.Run(script, null, settings)).State, $"state with seed {seed}");
            ExpectNewestOrders(world, await world.ReadAll());
        }
    }

    private static async Task ChangedRecordIsSentAgain()
    {
        await using var world = await TopicWorld.Create(OrderCount);
        var changed = world.Inner.OriginalOrders["70"] with { Amount = 12345.678 };
        var changesSource = new ActionBeforeSecondPass(world.Inner, () => world.Inner.Tables.Save(changed, CancellationToken.None), TopicWorld.ScriptName);
        Expect.Equal(RunState.Passed, (await world.Run(world.CreateScript(TopicWorld.SendEvents()), changesSource)).State, "state");
        var newest = (await world.ReadAll()).NewestOfEachKey()["70"].Body!;
        Expect.That(JsonValues.AreSame(OrderEvents.ToEvent(changed), newest), $"the newest values in the last message, but it is {newest.ToJsonString()}");
    }

    private static async Task OtherFormatIsRefused()
    {
        await using var world = await TopicWorld.Create(OrderCount);
        var before = (await world.ReadAll()).Count;
        var mistake = Reflow.Table<Order>("ORDERS").Send(TopicWorld.Connect(), order => new { order.OrderId, order.CustomerId, Country = "DE", order.Kind, order.Amount, CreatedAt = new DateTimeOffset(order.CreatedAt).ToUnixTimeMilliseconds() }).Definition;
        var run = await world.Run(world.CreateScript(mistake));
        Expect.That(run.State is RunState.Stopped or RunState.NeedsDecision, $"the run not to pass, but it is {run.State}");
        Expect.Equal(before, (await world.ReadAll()).Count, "messages");
        Expect.That((await world.Inner.ReportOn(run)).FirstItems[0].Reason.Contains("createdAt"), "the field in the reason");
    }

    private static async Task LargeMessageIsPutAside()
    {
        await using var world = await TopicWorld.Create(20, []);
        await OrderEvents.SendBodies(world.Address, world.Topic, Enumerable.Range(1, 40).Select(number => ($"old-{number}", (string?)"""{"orderId":1,"text":"short"}""")));
        var definition = Reflow.Table<Order>("ORDERS").Send(TopicWorld.Connect(), order => new { order.OrderId, Text = order.OrderId == 70 ? new string('x', 2_000_000) : "short" }).Definition;
        var run = await world.Run(world.CreateScript(definition), null, TestWorld.QuickSettings with { OpenPercentBeforeStop = 100 });
        Expect.Equal(RunState.NeedsDecision, run.State, "state");
        var items = (await world.Inner.ReportOn(run)).FirstItems;
        Expect.Equal("70", string.Join(',', items.Select(item => item.RecordId)), "records put aside");
        Expect.Equal(19, (await world.ReadAll()).Count(message => !message.Key.StartsWith("old-", StringComparison.Ordinal)), "messages of the others");
    }

    private static async Task PartitionerIsFound()
    {
        foreach (var (partitioner, findPartition) in new (Partitioner, Func<string, int, int>)[] { (Partitioner.ConsistentRandom, KeyHashes.FindCrc32Partition), (Partitioner.Murmur2Random, KeyHashes.FindMurmur2Partition) })
        {
            await using var world = await TopicWorld.Create(40, partitioner: partitioner);
            Expect.Equal(RunState.Passed, (await world.Run(world.CreateScript(TopicWorld.SendEvents()))).State, "state");
            Expect.That((await world.ReadAll()).All(message => findPartition(message.Key, 4) == message.Partition), $"every message in the partition of {partitioner}");
        }
    }

    private static async Task WrongPartitionerIsRefused()
    {
        await using var world = await TopicWorld.Create(20);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => world.Run(world.CreateScript(TopicWorld.SendEvents(), world.Settings with { Partitioner = "crc32" })));
        Expect.That(problem.Message.Contains("murmur2"), $"the right one in the message, but it is: {problem.Message}");
        await world.Run(world.CreateScript(TopicWorld.SendEvents(), world.Settings with { Partitioner = "murmur2" }));
    }

    private static async Task MissingTopicIsRefused()
    {
        await using var world = await TopicWorld.Create(20);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => world.Run(world.CreateScript(TopicWorld.SendEvents(), world.Settings with { Topic = "nobody.has.this" })));
        Expect.That(problem.Message.Contains("nobody.has.this"), $"the topic in the message, but it is: {problem.Message}");
    }

    private static void ExpectNewestOrders(TopicWorld world, IEnumerable<ReceivedMessage> messages)
    {
        var newest = messages.NewestOfEachKey();
        foreach (var (id, order) in world.Inner.OriginalOrders)
            Expect.That(newest.TryGetValue(id, out var message) && JsonValues.AreSame(OrderEvents.ToEvent(order), message.Body), $"order {id} to be the last message of its key, but it is {newest.GetValueOrDefault(id)?.Text ?? "not there"}");
    }
}
