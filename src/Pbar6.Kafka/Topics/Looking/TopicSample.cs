namespace Pbar6.Kafka.Topics.Looking;

public sealed record TopicSample(int PartitionCount, IReadOnlyList<LookedMessage> Messages)
{
    public IReadOnlyList<JsonObject> Bodies { get; } = Messages.Select(message => message.Body).OfType<JsonObject>().ToList();
}
