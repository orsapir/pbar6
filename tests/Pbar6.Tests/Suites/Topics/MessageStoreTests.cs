using Confluent.Kafka;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.TestData.Orders;
using Pbar6.TestData.Topics;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Contracts;
using Pbar6.Tests.World.Topics;

namespace Pbar6.Tests.Suites.Topics;

public static class MessageStoreTests
{
    private const int EventCount = 300;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("every message is stored once, also when the store starts again", EveryMessageIsStoredOnce),
        new("stores that run together and are stopped in the middle store every message once", StoresThatStopLoseNothing),
        new("messages that Kafka deleted too early are reported as lost", EarlyDeletionIsReported),
        new("stored messages keep the contract of a source", StoredMessagesKeepContract),
        new("the newest message of a record counts, and a deleted record is gone", NewestMessageCounts),
        new("old messages are deleted from the table, and the store goes on after them", OldMessagesAreDeleted),
        new("no message is deleted from the table, unless the settings say keepDays", NothingIsDeletedByItself),
        new("a message that is not text stops the store and is not lost", BinaryMessageStopsStore),
    ];

    private static async Task EveryMessageIsStoredOnce()
    {
        await using var world = await TopicWorld.Create(10, MadeUpData.CreateOrders(EventCount, 5));
        Expect.Equal((long)EventCount, await world.CreateCapture().Run(true, CancellationToken.None), "copied messages");
        await OrderEvents.Send(world.Address, world.Topic, MadeUpData.CreateOrders(50, 6));
        Expect.Equal(50L, await world.CreateCapture().Run(true, CancellationToken.None), "messages copied by the second start");
        await ExpectSameAsTopic(world);
        var status = await world.CreateCapture().ReadStatus(CancellationToken.None);
        Expect.Equal((EventCount + 50L, 0L, 0), (status.Stored, status.Waiting, status.Gaps.Count), "status");
    }

    private static async Task StoresThatStopLoseNothing()
    {
        await using var world = await TopicWorld.Create(10, MadeUpData.CreateOrders(EventCount, 5));
        var sending = Task.Run(async () =>
        {
            for (var part = 0; part < 8; part++)
            {
                await OrderEvents.Send(world.Address, world.Topic, MadeUpData.CreateOrders(100, part + 10));
                await Task.Delay(400);
            }
        });
        foreach (var milliseconds in new[] { 900, 1_700 })
        {
            using var stop = new CancellationTokenSource(milliseconds);
            await Task.WhenAll(world.CreateCapture().Run(false, stop.Token), world.CreateCapture().Run(false, stop.Token));
        }
        await sending;
        await world.CreateCapture().Run(true, CancellationToken.None);
        await ExpectSameAsTopic(world);
    }

    private static async Task EarlyDeletionIsReported()
    {
        await using var world = await TopicWorld.Create(10);
        await world.CreateCapture().Run(true, CancellationToken.None);
        var before = await Count(world);
        await LoseOldMessages(world);
        await world.CreateCapture().Run(true, CancellationToken.None);
        var status = await world.CreateCapture().ReadStatus(CancellationToken.None);
        Expect.That(status.Gaps.Count > 0 && status.Gaps.All(gap => gap.To > gap.From), "gaps");
        var left = await world.ReadAll();
        Expect.Equal(before + left.Count, await Count(world), "stored messages");
    }

    private static async Task StoredMessagesKeepContract()
    {
        var orders = MadeUpData.CreateOrders(40, 5).ToList();
        await using var world = await TopicWorld.Create(10, orders.Concat(orders.Take(15)));
        await world.CreateCapture().Run(true, CancellationToken.None);
        await SourceContract.Check(world.Stored, orders.Select(order => order.OrderId.ToString()).ToList(), "987654321");
    }

    private static async Task NewestMessageCounts()
    {
        await using var world = await TopicWorld.Create(10, []);
        await OrderEvents.SendBodies(world.Address, world.Topic, Enumerable.Range(1, 30).Select(number => ($"k{number}", (string?)$$"""{"orderId":"r{{number}}","kind":"old"}""")));
        await OrderEvents.SendBodies(world.Address, world.Topic, [("k1", """{"orderId":"r1","kind":"new"}"""), .. Enumerable.Range(2, 25).Select(number => ($"k{number}", (string?)null))]);
        await world.CreateCapture().Run(true, CancellationToken.None);
        var records = await world.Stored.ReadNext(KeyRange.Everything, new BatchLimit(3, long.MaxValue), CancellationToken.None);
        Expect.Equal("k1,k27,k28,k29,k30", string.Join(',', await ReadIds(world)), "records that still exist");
        Expect.Equal("new", records[0].Fields["kind"]?.GetValue<string>(), "kind of the changed record");
    }

    private static async Task OldMessagesAreDeleted()
    {
        await using var world = await TopicWorld.Create(10);
        await world.CreateCapture().Run(true, CancellationToken.None);
        await Task.Delay(50);
        Expect.Equal(40L, await world.Log.DeleteOlderThan(TimeSpan.FromMilliseconds(10), CancellationToken.None), "deleted messages");
        await OrderEvents.Send(world.Address, world.Topic, MadeUpData.CreateOrders(20, 6));
        Expect.Equal(20L, await world.CreateCapture().Run(true, CancellationToken.None), "messages copied after that");
    }

    private static async Task NothingIsDeletedByItself()
    {
        await using var world = await TopicWorld.Create(10);
        await world.CreateCapture().Run(true, CancellationToken.None);
        await world.Inner.ExecuteSql($"update {TopicWorld.StoreTable} set CAPTURED_AT = CAPTURED_AT - {(long)TimeSpan.FromDays(100).TotalMilliseconds}");
        await OrderEvents.Send(world.Address, world.Topic, MadeUpData.CreateOrders(20, 6));
        await world.CreateCapture().Run(true, CancellationToken.None);
        Expect.Equal(60L, await Count(world), "messages without keepDays, although 40 of them are 100 days old");
        await world.CreateCapture(world.Settings with { Store = world.Settings.Store! with { KeepDays = 14 } }).Run(true, CancellationToken.None);
        Expect.Equal(20L, await Count(world), "messages with keepDays");
    }

    private static async Task BinaryMessageStopsStore()
    {
        await using var world = await TopicWorld.Create(10);
        using (var producer = new ProducerBuilder<Null, byte[]>(new ProducerConfig { BootstrapServers = world.Address }).Build())
            await producer.ProduceAsync(new TopicPartition(world.Topic, 0), new Message<Null, byte[]> { Value = [0, 255, 254, 1] });
        var problem = await Expect.Throws<UserDecisionNeededException>(() => world.CreateCapture().Run(true, CancellationToken.None));
        Expect.That(problem.Message.Contains("not text"), $"the reason, but it is: {problem.Message}");
    }

    private static async Task<List<string>> ReadIds(TopicWorld world)
    {
        var ids = new List<string>();
        var range = KeyRange.Everything;
        while (await world.Stored.ReadNext(range, new BatchLimit(3, long.MaxValue), CancellationToken.None) is { Count: > 0 } page)
        {
            ids.AddRange(page.Select(record => record.Id));
            range = range with { AfterId = ids[^1] };
        }
        return ids;
    }

    private static async Task LoseOldMessages(TopicWorld world)
    {
        if (!TestWorld.UsesRealDatabases)
        {
            var large = new string('x', 100_000);
            for (var part = 0; part < 6; part++) await OrderEvents.SendBodies(world.Address, world.Topic, Enumerable.Range(1, 60).Select(number => ($"{part}-{number}", (string?)$$"""{"orderId":{{number}},"text":"{{large}}"}""")));
            return;
        }
        await OrderEvents.Send(world.Address, world.Topic, MadeUpData.CreateOrders(80, 6));
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = world.Address }).Build();
        var newest = (await world.ReadAll()).GroupBy(message => message.Partition).Select(group => new TopicPartitionOffset(world.Topic, group.Key, group.Max(message => message.Offset)));
        await admin.DeleteRecordsAsync(newest);
    }

    private static async Task ExpectSameAsTopic(TopicWorld world)
    {
        var inTopic = (await world.ReadAll()).Select(message => $"{message.Partition}:{message.Offset} {message.Key} {message.Text}").Order(StringComparer.Ordinal).ToList();
        var inTable = await world.Inner.OrderDatabase.Query(session => session.Read($"select PARTITION_NO, OFFSET_NO, MESSAGE_KEY, BODY from {TopicWorld.StoreTable}", row => $"{row.Number(0)}:{row.Number(1)} {row.Text(2)} {row.TextOrNull(3)}"), CancellationToken.None);
        Expect.That(inTopic.SequenceEqual(inTable.Order(StringComparer.Ordinal)), $"the table to equal the topic, but it has {inTable.Count} messages and the topic {inTopic.Count}");
    }

    private static Task<long> Count(TopicWorld world) => world.Log.Count(CancellationToken.None);
}
