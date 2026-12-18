namespace Pbar6.Core.Databases.Targets;

public interface ITargetValueFormat
{
    JsonSerializerOptions SerializerOptions { get; }

    JsonNode? AsStored(JsonNode? value);
}
