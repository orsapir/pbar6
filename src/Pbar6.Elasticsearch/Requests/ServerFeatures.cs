namespace Pbar6.Elasticsearch.Requests;

public sealed record ServerFeatures(string Product, Version Version)
{
    private const string OpenSearch = "opensearch";

    private static readonly Version FirstWithoutTypes = new(7, 0);
    private static readonly Version FirstWithRequiredAlias = new(7, 10);

    public bool IsSupported => IsOpenSearch || Version >= FirstWithoutTypes;

    public bool CanRequireAlias => IsOpenSearch || Version >= FirstWithRequiredAlias;

    private bool IsOpenSearch => Product == OpenSearch;

    public static ServerFeatures Read(JsonObject answer)
    {
        var version = answer["version"]!;
        var number = version["number"]!.GetValue<string>().Split('-')[0];
        return new ServerFeatures(version["distribution"]?.GetValue<string>() ?? "Elasticsearch", Version.Parse(number));
    }
}
