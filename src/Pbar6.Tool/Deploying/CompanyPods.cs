using System.Text.Json.Serialization;
using Pbar6.Core.Problems;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Deploying;

public sealed record CompanyPods
{
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly string[] OnlyForPages = ["image", "places", "productionChanges", "workers", "mostCommandsAtOnce", "host", "gitlab", "secrets", "uiResources", "workerResources"];

    public IReadOnlyDictionary<string, string> Labels { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Annotations { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    public bool TrustedCertificates { get; init; }

    public bool Seccomp { get; init; } = true;

    public bool PodFailurePolicy { get; init; } = true;

    public int ReplacementsForDeadPods { get; init; } = 1_000;

    public JsonObject Pod { get; init; } = [];

    public JsonObject Resources { get; init; } = new() { ["requests"] = new JsonObject { ["cpu"] = "500m", ["memory"] = "512Mi" }, ["limits"] = new JsonObject { ["memory"] = "1Gi" } };

    [JsonExtensionData]
    public IDictionary<string, JsonElement> Others { get; init; } = new Dictionary<string, JsonElement>();

    public static CompanyPods Read(RepositoryFolder repository)
    {
        var file = Path.Combine(repository.Path, "company", "openshift.json");
        if (!File.Exists(file)) return new CompanyPods();
        try
        {
            var company = JsonSerializer.Deserialize<CompanyPods>(File.ReadAllText(file), Format)!;
            var unknown = company.Others.Keys.Except(OnlyForPages).ToList();
            return unknown.Count == 0 ? company : throw new JsonException($"Nothing is called '{string.Join("' or '", unknown)}'. docs/openshift.md lists the names.");
        }
        catch (JsonException problem)
        {
            throw new UserDecisionNeededException($"company/openshift.json is not right. {problem.Message} Nothing was started.");
        }
    }
}
