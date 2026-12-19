using Pbar6.Core.Problems;

namespace Pbar6.Elasticsearch.Naming.Calculating;

public sealed class CalculatedNameParts
{
    private readonly IReadOnlyDictionary<string, ICalculatedNamePart> partByName;

    public CalculatedNameParts(IEnumerable<ICalculatedNamePart> parts)
    {
        var groups = parts.GroupBy(part => part.Name).ToList();
        if (groups.FirstOrDefault(group => group.Count() > 1) is { } twice) throw new UserDecisionNeededException($"Two classes calculate {twice.Key}(): {string.Join(" and ", twice.Select(part => part.GetType().Name))}. Give one of them another name.");
        partByName = groups.ToDictionary(group => group.Key, group => group.Single());
    }

    public IEnumerable<string> Names => partByName.Keys;

    public (string? Value, string? Problem) Calculate(string name, JsonObject document, DateTime utcNow)
    {
        if (!partByName.TryGetValue(name, out var part)) return (null, $"nothing calculates {name}(), which is part of the name of its index");
        try
        {
            return part.Calculate(Copy(document), utcNow) is { Length: > 0 } value ? (value.ToLowerInvariant(), null) : (null, $"{name}() gave no value, and it is part of the name of its index");
        }
        catch (Exception problem)
        {
            return (null, $"{name}(), which is part of the name of its index, could not be calculated: {problem.Message}");
        }
    }

    private static JsonObject Copy(JsonObject document) => (JsonObject)JsonNode.Parse(document.ToJsonString())!;
}
