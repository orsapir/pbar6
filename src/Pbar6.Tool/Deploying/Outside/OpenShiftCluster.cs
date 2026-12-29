using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Tool.Deploying.Outside;

public sealed class OpenShiftCluster(PlatformSettings settings) : ICluster
{
    private const int MostLines = 5_000;
    private const string Paused = """{"spec":{"suspend":true}}""";

    private OpenShiftSettings Place => FindPlace(settings);

    public static OpenShiftSettings FindPlace(PlatformSettings settings) => settings.OpenShift ?? throw new UserDecisionNeededException($$"""
        pbar does not know where '{{SettingsFiles.CurrentPlace}}' is in OpenShift. Write it into config/places/{{SettingsFiles.CurrentPlace}}.json, with the address that 'oc whoami --show-server' shows:
        "openShift": { "server": "https://api.CLUSTER:6443", "project": "PROJECT" }
        Nothing was started.
        """);

    public async Task EnsureMayStart(CancellationToken cancellation)
    {
        var server = (await Call(null, cancellation, "config", "view", "--minify", "-o", "jsonpath={.clusters[0].cluster.server}")).Output;
        if (server.TrimEnd('/') != Place.Server.TrimEnd('/')) throw new UserDecisionNeededException($"""
            {(server.Length == 0 ? "You are not logged in to OpenShift." : $"You are logged in to {server}, but '{SettingsFiles.CurrentPlace}' is another cluster.")} Log in first, and then type the same command again:
            oc login {Place.Server}
            Nothing was started.
            """);
        var (_, answer, problem) = await Call(null, cancellation, "auth", "can-i", "create", "jobs.batch", "--namespace", Place.Project);
        if (answer != "yes") throw new UserDecisionNeededException($"""
            Your login may not start jobs in the project {Place.Project}, or it is too old. {problem}
            Log in again: oc login {Place.Server}
            Where people may not start anything, GitLab does it. The same command with --{DeployWish.LinkOption} shows its page. Nothing was started.
            """);
    }

    public async Task<IReadOnlyList<string>> FindMissingSecrets(IReadOnlyList<string> names, CancellationToken cancellation)
    {
        var missing = new List<string>();
        foreach (var name in names)
            if ((await Call(null, cancellation, "get", "secret", name, "--namespace", Place.Project, "-o", "name")).Problem.Contains("NotFound", StringComparison.Ordinal)) missing.Add(name);
        return missing;
    }

    public async Task Create(IReadOnlyList<JsonObject> resources, CancellationToken cancellation)
    {
        foreach (var resource in resources) await Require(resource.ToJsonString(), cancellation, resource["kind"]!.GetValue<string>() == "Job" ? "create" : "apply", "--namespace", Place.Project, "-f", "-");
    }

    public async Task<IReadOnlyList<PodState>> ReadPods(string job, CancellationToken cancellation) =>
        ReadItems(await Require(null, cancellation, "get", "pods", "--namespace", Place.Project, "--selector", $"{JobWriter.NameLabel}={job}", "-o", "json")).Select(PodState.Read).ToList();

    public async Task<string> ReadLog(string pod, CancellationToken cancellation) => (await Call(null, cancellation, "logs", pod, "--namespace", Place.Project, "--tail", $"{MostLines}")).Output;

    public async Task<string> FindTrouble(string job, CancellationToken cancellation) =>
        ReadItems(await Require(null, cancellation, "get", "events", "--namespace", Place.Project, "--field-selector", $"involvedObject.name={job}", "--sort-by", ".lastTimestamp", "-o", "json")).LastOrDefault()?["message"]?.GetValue<string>() ?? "";

    public async Task<bool> TryPause(string job, CancellationToken cancellation) =>
        (await Call(null, cancellation, "patch", "job", job, "--namespace", Place.Project, "--type", "merge", "--patch", Paused, "-o", "jsonpath={.spec.suspend}")).Output == "true";

    private static IEnumerable<JsonObject> ReadItems(string json) => JsonNode.Parse(json)!["items"]!.AsArray().Select(item => item!.AsObject());

    private static async Task<string> Require(string? input, CancellationToken cancellation, params string[] arguments)
    {
        var answer = await Call(input, cancellation, arguments);
        return answer.ExitCode == 0 ? answer.Output : throw new UserDecisionNeededException($"OpenShift refused 'oc {arguments[0]}': {answer.Problem}");
    }

    private static Task<(int ExitCode, string Output, string Problem)> Call(string? input, CancellationToken cancellation, params string[] arguments) => ExternalProgram.Run(new ProcessStartInfo("oc", arguments), input, cancellation);
}
