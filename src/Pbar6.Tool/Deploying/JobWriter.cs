using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Tool.Deploying;

public sealed record JobWriter(string Name, DeployWish Wish, string Image, string Project, JsonObject Settings, CompanyPods Company)
{
    public const string NameLabel = "app.kubernetes.io/instance";

    private const string SettingsNote = "pbar6/settings";
    private const string CertificatesName = "pbar6-certificates";
    private const string CertificatesFile = "ca-bundle.crt";
    private const int SecondsToEnd = 60;
    private const int DaysToKeep = 7;

    private JsonArray Words => new([.. Wish.Words.Concat(Wish.Command == DeployWish.RunCommand && Wish.RunName is null ? [$"--{DeployWish.NameOption}", Name] : []).Select(word => (JsonNode)word)]);

    public IReadOnlyList<JsonObject> Write() => Company.TrustedCertificates ? [DescribeCertificates(), DescribeJob()] : [DescribeJob()];

    private JsonObject DescribeJob()
    {
        var spec = new JsonObject
        {
            ["parallelism"] = Wish.Pods,
            ["backoffLimit"] = Company.ReplacementsForDeadPods,
            ["activeDeadlineSeconds"] = (long)TimeSpan.FromHours(Wish.MostHours).TotalSeconds,
            ["ttlSecondsAfterFinished"] = (long)TimeSpan.FromDays(DaysToKeep).TotalSeconds,
            ["template"] = new JsonObject
            {
                ["metadata"] = new JsonObject { ["labels"] = DescribeLabels(), ["annotations"] = DescribeNotes(new() { [SettingsNote] = Settings.ToJsonString() }) },
                ["spec"] = DescribePod(),
            },
        };
        if (Company.PodFailurePolicy) spec["podFailurePolicy"] = new JsonObject
        {
            ["rules"] = new JsonArray(
                new JsonObject { ["action"] = "Ignore", ["onPodConditions"] = new JsonArray(new JsonObject { ["type"] = "DisruptionTarget" }) },
                new JsonObject { ["action"] = "FailJob", ["onExitCodes"] = new JsonObject { ["containerName"] = "worker", ["operator"] = "In", ["values"] = new JsonArray(ExitCode.NeedsDecision, ExitCode.Stopped, ExitCode.Refused) } }),
        };
        return new JsonObject
        {
            ["apiVersion"] = "batch/v1",
            ["kind"] = "Job",
            ["metadata"] = new JsonObject { ["name"] = Name, ["namespace"] = Project, ["labels"] = DescribeLabels(), ["annotations"] = DescribeNotes([]) },
            ["spec"] = spec,
        };
    }

    private JsonObject DescribePod()
    {
        var mounts = ListMounts().ToList();
        var security = new JsonObject { ["runAsNonRoot"] = true };
        if (Company.Seccomp) security["seccompProfile"] = new JsonObject { ["type"] = "RuntimeDefault" };
        return JsonMerge.Merge(Company.Pod, new JsonObject
        {
            ["restartPolicy"] = "Never",
            ["terminationGracePeriodSeconds"] = SecondsToEnd,
            ["securityContext"] = security,
            ["containers"] = new JsonArray(new JsonObject
            {
                ["name"] = "worker",
                ["image"] = Image,
                ["command"] = new JsonArray("dotnet", $"/app/{Wish.Script}.dll"),
                ["args"] = Words,
                ["env"] = DescribeEnvironment(),
                ["resources"] = Company.Resources.DeepClone(),
                ["securityContext"] = new JsonObject { ["allowPrivilegeEscalation"] = false, ["readOnlyRootFilesystem"] = true, ["capabilities"] = new JsonObject { ["drop"] = new JsonArray("ALL") } },
                ["volumeMounts"] = new JsonArray([.. mounts.Select(mount => new JsonObject { ["name"] = mount.Name, ["mountPath"] = mount.Path })]),
            }),
            ["volumes"] = new JsonArray([.. mounts.Select(mount => new JsonObject { ["name"] = mount.Name, [mount.Kind] = mount.Source })]),
        });
    }

    private IEnumerable<(string Name, string Path, string Kind, JsonObject Source)> ListMounts()
    {
        yield return ("settings", "/settings", "downwardAPI", new() { ["items"] = new JsonArray(new JsonObject { ["path"] = "settings.json", ["fieldRef"] = new JsonObject { ["fieldPath"] = $"metadata.annotations['{SettingsNote}']" } }) });
        yield return ("temporary", "/tmp", "emptyDir", []);
        if (Company.TrustedCertificates) yield return ("certificates", "/certificates", "configMap", new() { ["name"] = CertificatesName, ["items"] = new JsonArray(new JsonObject { ["key"] = CertificatesFile, ["path"] = CertificatesFile }) });
        foreach (var name in SecretNames.FindIn(Settings)) yield return ($"secret-{name}", SecretNames.Folder + name, "secret", new() { ["secretName"] = name, ["optional"] = true });
    }

    private JsonArray DescribeEnvironment()
    {
        var variables = new Dictionary<string, string>(Company.Environment) { [SettingsFiles.CompleteFileVariable] = "/settings/settings.json" };
        if (Company.TrustedCertificates) variables["SSL_CERT_FILE"] = $"/certificates/{CertificatesFile}";
        return new JsonArray([.. variables.Select(variable => new JsonObject { ["name"] = variable.Key, ["value"] = variable.Value })]);
    }

    private JsonObject DescribeLabels() => Merge(Company.Labels, new() { ["app.kubernetes.io/name"] = "pbar6", [NameLabel] = Name, ["app.kubernetes.io/component"] = Wish.Command });

    private JsonObject DescribeNotes(Dictionary<string, string> more) => Merge(Company.Annotations, new(more) { ["pbar6/command"] = Wish.Text });

    private static JsonObject Merge(IReadOnlyDictionary<string, string> ofCompany, Dictionary<string, string> own) => new(ofCompany.Where(entry => !own.ContainsKey(entry.Key)).Concat(own).Select(entry => KeyValuePair.Create(entry.Key, (JsonNode?)entry.Value)));

    private static JsonObject DescribeCertificates() => new()
    {
        ["apiVersion"] = "v1",
        ["kind"] = "ConfigMap",
        ["metadata"] = new JsonObject { ["name"] = CertificatesName, ["labels"] = new JsonObject { ["config.openshift.io/inject-trusted-cabundle"] = "true" } },
    };
}
