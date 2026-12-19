using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Naming;

namespace Pbar6.Elasticsearch.Schemas;

public sealed class IndexSchemas(IndexNaming naming, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> renamedFieldsByVersion)
{
    public static readonly IndexSchemas AllTheSame = new(IndexNaming.Unknown, new Dictionary<string, IReadOnlyDictionary<string, string>>());

    public bool Knows(string index) => renamedFieldsByVersion.Count == 0 || naming.FindVersion(index) is not { } version || renamedFieldsByVersion.ContainsKey(version);

    public string? FindVersion(string index) => naming.FindVersion(index);

    public string DescribeUnknownVersion(string index) =>
        $"{index} has the schema version {naming.FindVersion(index)}, which is not in 'schemas' of the settings. Add it there with the fields that were renamed, or with {{}} when none was.";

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

    public IReadOnlyList<string> ListStoredNames(string commonName) => renamedFieldsByVersion.Values.Select(renamed => renamed.GetValueOrDefault(commonName, commonName)).DefaultIfEmpty(commonName).Distinct().ToList();

    private IReadOnlyDictionary<string, string> FindRenamedFields(string index)
    {
        if (!Knows(index)) throw new UserDecisionNeededException(DescribeUnknownVersion(index));
        return naming.FindVersion(index) is { } version ? renamedFieldsByVersion.GetValueOrDefault(version, NoRenamedFields) : NoRenamedFields;
    }

    private static readonly IReadOnlyDictionary<string, string> NoRenamedFields = new Dictionary<string, string>();
}
