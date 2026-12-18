using Pbar6.Elasticsearch.Reindexing;

namespace Pbar6.Elasticsearch.Schemas;

public sealed class IndexSchemas(IndexNamePattern? pattern, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> renamedFieldsByVersion)
{
    public static readonly IndexSchemas AllTheSame = new(null, new Dictionary<string, IReadOnlyDictionary<string, string>>());

    public JsonObject ToCommonNames(string index, JsonObject document)
    {
        foreach (var (commonName, storedName) in FindRenamedFields(index))
            if (FieldPath.TryTake(document, storedName, out var value)) document[commonName] = value;
        return document;
    }

    public JsonObject ToStoredNames(string index, JsonObject fields)
    {
        var stored = (JsonObject)fields.DeepClone();
        foreach (var (commonName, storedName) in FindRenamedFields(index))
            if (FieldPath.TryTake(stored, commonName, out var value)) FieldPath.Put(stored, storedName, value);
        return stored;
    }

    public string ToStoredName(string index, string commonName) => FindRenamedFields(index).GetValueOrDefault(commonName, commonName);

    private IReadOnlyDictionary<string, string> FindRenamedFields(string index) =>
        pattern?.FindVersion(index) is { } version && renamedFieldsByVersion.TryGetValue(version, out var renamedFields) ? renamedFields : new Dictionary<string, string>();
}
