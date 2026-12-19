using Confluent.Kafka;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Topics.Looking;
using Pbar6.Kafka.Topics.Partitioning;
using Pbar6.Scripting.Configuration.Data.Topics;

namespace Pbar6.Kafka.Topics;

public sealed class KafkaTopic(string name, TopicSettings settings, KafkaCluster cluster) : IMessageTopic
{
    private readonly NewestMessages newest = new(cluster, settings.Topic);

    public string Name => name;

    public ITargetValueFormat ValueFormat { get; } = MessageFormat.Create(settings.FieldNames);

    public async Task EnsureUsable(CancellationToken cancellation)
    {
        var sample = await newest.Read(cancellation);
        if (sample.PartitionCount == 0) throw new UserDecisionNeededException($"{cluster.Name} has no topic {settings.Topic}, or this user may not see it.");
        if (sample.Messages.Count > 0 && sample.Bodies.Count == 0) throw new UserDecisionNeededException($"The newest messages of {settings.Topic} are not JSON, and pbar6 only sends JSON.");
        await ChoosePartitioner(cancellation);
    }

    public async Task<IReadOnlyList<JsonObject>> ReadExamples(CancellationToken cancellation) => (await newest.Read(cancellation)).Bodies;

    public async Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation)
    {
        var sample = await newest.Read(cancellation);
        if (sample.PartitionCount == 0) return [new FieldConcern("every field", Concern.CertainlyWrong, $"{cluster.Name} has no topic {settings.Topic}, or this user may not see it")];
        return MessageFields.Compare(sample.Bodies, fields);
    }

    public async Task<IReadOnlyList<SendReply>> Send(IReadOnlyList<OutgoingMessage> messages, CancellationToken cancellation)
    {
        var partitioner = await ChoosePartitioner(cancellation);
        var producer = cluster.FindProducer(partitioner);
        var replies = await Task.WhenAll(messages.Select(message => Send(producer, message, cancellation)));
        if (replies.FirstOrDefault(reply => reply.EndsProducer) is not null) cluster.Forget(partitioner);
        return replies.Select(reply => reply.Reply).ToList();
    }

    private async Task<Partitioner> ChoosePartitioner(CancellationToken cancellation) => PartitionerChooser.Choose(settings.Topic, settings.Partitioner, await newest.Read(cancellation));

    private async Task<FinishedSend> Send(IProducer<string, string> producer, OutgoingMessage message, CancellationToken cancellation)
    {
        var key = settings.KeyField is null ? message.Id : FieldPath.Read(message.Body, settings.KeyField)?.ToString();
        if (string.IsNullOrEmpty(key)) return new FinishedSend(new SendReply(message, WriteOutcome.Refused, "", $"it has no {settings.KeyField}, which is the key of the topic"));
        try
        {
            var arrived = await producer.ProduceAsync(settings.Topic, new Message<string, string> { Key = key, Value = message.Body.ToJsonString(ValueFormat.SerializerOptions) }, cancellation);
            return new FinishedSend(new SendReply(message, WriteOutcome.Written, $"{arrived.Partition.Value}:{arrived.Offset.Value}"));
        }
        catch (ProduceException<string, string> problem)
        {
            return new FinishedSend(new SendReply(message, KafkaProblems.Judge(cluster.Name, problem.Error), "", problem.Error.Reason), problem.Error.IsFatal);
        }
    }

    private sealed record FinishedSend(SendReply Reply, bool EndsProducer = false);
}
