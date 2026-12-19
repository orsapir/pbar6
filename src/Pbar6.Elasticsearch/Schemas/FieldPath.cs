namespace Pbar6.Elasticsearch.Schemas;

public static class FieldPath
{
    private const char Separator = '.';

    public static bool TryTake(JsonObject document, string path, out JsonNode? value)
    {
        value = null;
        if (!path.Contains(Separator))
        {
            if (!document.TryGetPropertyValue(path, out value)) return false;
            document.Remove(path);
            return true;
        }
        var (firstName, rest) = SplitFirst(path);
        if (document[firstName] is not JsonObject child || !TryTake(child, rest, out value)) return false;
        if (child.Count == 0) document.Remove(firstName);
        return true;
    }

    public static JsonNode? Read(JsonObject document, string path)
    {
        if (!path.Contains(Separator)) return document[path];
        var (firstName, rest) = SplitFirst(path);
        return document[firstName] is JsonObject child ? Read(child, rest) : null;
    }

    public static void Put(JsonObject document, string path, JsonNode? value)
    {
        if (!path.Contains(Separator))
        {
            document[path] = value;
            return;
        }
        var (firstName, rest) = SplitFirst(path);
        if (document[firstName] is not JsonObject child) document[firstName] = child = [];
        Put(child, rest, value);
    }

    private static (string FirstName, string OtherNames) SplitFirst(string path) => (path[..path.IndexOf(Separator)], path[(path.IndexOf(Separator) + 1)..]);
}
