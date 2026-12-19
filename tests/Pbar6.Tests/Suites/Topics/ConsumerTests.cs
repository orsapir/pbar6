using Confluent.Kafka;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Watching;
using Pbar6.Scripting.Configuration.Data.Topics;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Topics;

namespace Pbar6.Tests.Suites.Topics;

public static class ConsumerTests
{
    private const string Group = "billing";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the unread messages of a consumer group slow a run down or pause it", UnreadMessagesAreCounted),
        new("a consumer group that never read the topic is reported", UnknownGroupIsReported),
    ];

    private static async Task UnreadMessagesAreCounted()
    {
        await using var world = await TopicWorld.Create(20);
        await ReadAndCommit(world, 10);
        using var cluster = world.ConnectCluster();
        Expect.Equal(30L, await new ConsumerLagSignal(cluster, world.Topic, Group, new ConsumerSettings()).CountUnread(CancellationToken.None), "unread messages");
        foreach (var (slowDown, stop, expected) in new[] { (50L, 100L, LoadLevel.Calm), (20L, 100L, LoadLevel.High), (10L, 20L, LoadLevel.Critical) })
            Expect.Equal(expected, await new ConsumerLagSignal(cluster, world.Topic, Group, new ConsumerSettings { SlowDownAbove = slowDown, StopAbove = stop }).Read(CancellationToken.None), $"level with the limits {slowDown} and {stop}");
    }

    private static async Task UnknownGroupIsReported()
    {
        await using var world = await TopicWorld.Create(20);
        using var cluster = world.ConnectCluster();
        await Expect.Throws<UserDecisionNeededException>(() => new ConsumerLagSignal(cluster, world.Topic, "billin", new ConsumerSettings { StopAbove = 1 }).Read(CancellationToken.None));
    }

    private static Task ReadAndCommit(TopicWorld world, int messages) => Task.Run(() =>
    {
        using var consumer = new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig { BootstrapServers = world.Address, GroupId = Group, EnableAutoCommit = false, AutoOffsetReset = AutoOffsetReset.Earliest }).Build();
        consumer.Subscribe(world.Topic);
        for (var read = 0; read < messages; read++) consumer.Commit(consumer.Consume(TimeSpan.FromSeconds(20)) ?? throw new TestFailedException("no message came"));
        consumer.Close();
    });
}
