using Pbar6.Core.Problems;

namespace Pbar6.Files;

public sealed class FileFolder(string path)
{
    public bool Exists => Directory.Exists(path);

    public IReadOnlyList<JsonObject> ReadLines(string file)
    {
        var fullPath = Path.Combine(path, file);
        if (!File.Exists(fullPath)) throw new UserDecisionNeededException($"There is no file {fullPath}.");
        return File.ReadLines(fullPath).Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => (JsonObject)JsonNode.Parse(line)!).ToList();
    }
}
