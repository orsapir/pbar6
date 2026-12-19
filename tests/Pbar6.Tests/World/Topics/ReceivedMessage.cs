namespace Pbar6.Tests.World.Topics;

public sealed record ReceivedMessage(int Partition, long Offset, string Key, string? Text)
{
    public JsonObject? Body => Text is null ? null : (JsonObject)JsonNode.Parse(Text)!;
}
