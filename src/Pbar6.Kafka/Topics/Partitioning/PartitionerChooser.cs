using Confluent.Kafka;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Topics.Looking;

namespace Pbar6.Kafka.Topics.Partitioning;

public static class PartitionerChooser
{
    public const string Unchecked = "unchecked";

    private const int FewestKeys = 10;
    private const double FittingShare = 0.95;

    private static readonly IReadOnlyDictionary<string, (Partitioner Partitioner, Func<string, int, int> FindPartition)> Known = new Dictionary<string, (Partitioner, Func<string, int, int>)>
    {
        ["crc32"] = (Partitioner.ConsistentRandom, KeyHashes.FindCrc32Partition),
        ["murmur2"] = (Partitioner.Murmur2Random, KeyHashes.FindMurmur2Partition),
    };

    public static Partitioner Choose(string topic, string? wanted, TopicSample sample)
    {
        if (wanted == Unchecked || sample.PartitionCount == 1) return Partitioner.ConsistentRandom;
        if (wanted is not null && !Known.ContainsKey(wanted)) throw new UserDecisionNeededException($"'partitioner' of {topic} is {wanted}, but it can only be {string.Join(", ", Known.Keys)} or {Unchecked}.");
        var keys = sample.Messages.Where(message => message.Key is not null).DistinctBy(message => message.Key).ToList();
        if (keys.Count < FewestKeys) return wanted is not null ? Known[wanted].Partitioner : throw new UserDecisionNeededException($"{topic} has too few messages to see how its keys choose a partition. Set 'partitioner': murmur2 for Java and Flink, crc32 for C#.");
        var fitting = Known.Where(candidate => keys.Count(message => candidate.Value.FindPartition(message.Key!, sample.PartitionCount) == message.Partition) >= keys.Count * FittingShare).Select(candidate => candidate.Key).ToList();
        if (wanted is null && fitting.Count > 0 || wanted is not null && fitting.Contains(wanted)) return Known[wanted ?? fitting[0]].Partitioner;
        throw new UserDecisionNeededException(fitting.Count > 0
            ? $"The messages of {topic} use {fitting[0]} to choose a partition, but the settings say {wanted}. With the wrong one, messages of the same key would come in the wrong order."
            : $"The messages of {topic} choose their partition in a way that pbar6 does not know. Messages of the same key could come in the wrong order. Check 'keyField', or set 'partitioner' to {Unchecked} when the order does not matter.");
    }
}
