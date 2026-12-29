using System.Diagnostics;
using System.Text.Json.Nodes;
using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Commands.Running.Starting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Clocks;
using Pbar6.Tests.World.Deploying;
using Pbar6.Tests.World.Helpers;
using Pbar6.Tool.Commands.Deploying;
using Pbar6.Tool.Deploying;
using Pbar6.Tool.Deploying.Outside;
using Pbar6.Tool.Repository;

namespace Pbar6.Tests.Suites.Commands;

public static class DeployTests
{
    private const string Settings = """
        { "taskStorage": "tasks", "dataSources": { "tasks": { "type": "oracle", "secretFile": "/secrets/pbar6-tasks/connection" }, "search": { "type": "elasticsearch", "secretFile": "/secrets/search/address", "username": "pbar6", "passwordFile": "/secrets/search/password" } } }
        """;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a deployed command needs its dates before anything is built", DatesComeFirst),
        new("a deployed command is a job that ends by itself, and a refusal is not tried again", JobEndsByItself),
        new("a deployed job has everything that the company wants from a pod", CompanyWishesAreInJob),
        new("a job that OpenShift can't start is paused and not deleted, with the reason", JobWithoutStartIsPaused),
        new("a deployment shows the first result and how to go on", FirstResultIsShown),
        new("in production a person starts a deployment, and only from the main branch", ProductionNeedsPersonAndMerge),
        new("the page in GitLab has the whole command in it", PageHasCommand),
        new("a person confirms in GitLab what changes production or may delete", PageNeedsConfirmation),
        new("many tasks suggest OpenShift, with a command that it understands", ManyTasksSuggestOpenShift),
    ];

    private static async Task ManyTasksSuggestOpenShift()
    {
        await using var world = await TestWorld.Create(1);
        foreach (var (typed, suggested) in new[]
        {
            ("rehearse --from 2026-12-01 --until 2026-12-08 --records 500", "run --from 2026-12-01 --until 2026-12-08 --full"),
            ("rehearse --everything --accept-size", "run --everything --accept-size --full"),
            ("run --full --everything --variant archive --use orders-db=other-db", "run --variant archive --use orders-db=other-db --everything --full"),
        })
        {
            var shown = Advise(typed, tasks: 11);
            Expect.That(shown[0].StartsWith("11 tasks are a lot", StringComparison.Ordinal), $"the number of tasks, but it says: {shown[0]}");
            Expect.Equal($"pbar deploy orders-country {suggested.Replace("run", "run --on laptop")}", shown[1].Trim(), $"command for '{typed}'");
            DeployWish.Read($"orders-country {suggested}".Split(' '), null).EnsureHasTimeRange();
        }
        Expect.That(Advise("rehearse", tasks: 11)[1].Contains("--from DATE --until DATE"), "dates that somebody has to fill in");
        Expect.Equal(0, Advise("rehearse --everything", tasks: 10).Count + Advise("rehearse --everything", tasks: 11, isPod: true).Count, "suggestions for few tasks, and in a pod");
        Expect.That(Advise("rehearse --everything", tasks: 11, isSetUp: false) is [var hint] && hint.Contains("no 'openShift' yet"), "a hint when OpenShift is not set up for the place");
        var run = await world.CreateEngine(world.CreateScript(TestWorld.FillCountry(), name: "orders-country@archive")).OpenOrJoin(new RunRequest(), CancellationToken.None);
        Expect.Equal($"pbar deploy orders-country run --on laptop --variant archive --name {run.Name}", Advise("run --everything --variant archive", tasks: 11, run: run)[1].Trim(), "command that goes on with a run");

        IReadOnlyList<string> Advise(string typed, int tasks, bool isPod = false, bool isSetUp = true, RunInfo? run = null)
        {
            var output = new RecordedOutput();
            var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), OpenShift = isSetUp ? new OpenShiftSettings { Server = "https://api:6443", Project = "here" } : null };
            var advice = new DeployAdvice(settings, new ExecutionSettings { RecordsPerChunk = 100 }, new CommandStarter(false, isPod, "laptop", [], null), new AssembledScript(world.CreateScript(TestWorld.FillCountry(), name: "orders-country@archive")), new CommandArguments(typed.Split(' ')), output);
            if (run is null) advice.ShowBeforeRun(tasks);
            else advice.ShowAtStart(run with { RecordCount = tasks * 100 });
            return output.Lines;
        }
    }

    private static async Task DatesComeFirst()
    {
        foreach (var words in new[] { "fill-country run", "fill-country run --from 2026-12-01", "compare-orders diffs", "compare-orders check --last-hours 0", "compare-orders watch" })
        {
            var cluster = new MadeUpCluster();
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Deploy(cluster, words));
            Expect.That(cluster.MustBeMerged is null && cluster.Created.Count == 0, $"nothing to be built or started by '{words}'");
            Expect.That(problem.Message.Contains("Nothing was") || problem.Message.Contains("--last-hours takes"), $"what is missing in '{words}', but it says: {problem.Message}");
        }
        await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster(), "fill-country run --full --name old-run"));
        foreach (var words in new[] { "fill-country", "", "--pods 3" }) await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster(), words));
        foreach (var words in new[] { "fill-country run --name old-run", "fill-country run --everything --full", "compare-orders diffs --everything", "compare-orders watch --last-hours 24", "fill-country status" })
        {
            var cluster = Running();
            await Deploy(cluster, words);
            Expect.Equal(1, cluster.Created.Count, $"jobs of '{words}'");
        }
    }

    private static async Task JobEndsByItself()
    {
        var cluster = Running();
        await Deploy(cluster, "fill-country run --from 2026-12-01 --until 2026-12-08 --variant archive --pods 5 --most-hours 3");
        var job = cluster.Created.Single();
        var (spec, pod) = (job["spec"]!, job["spec"]!["template"]!["spec"]!);
        var name = job["metadata"]!["name"]!.GetValue<string>();
        Expect.Equal("fill-country-run-261226-041200", name, "name of the job");
        Expect.Equal("Job here 5 10800 Never", $"{job["kind"]} {job["metadata"]!["namespace"]} {spec["parallelism"]} {spec["activeDeadlineSeconds"]} {pod["restartPolicy"]}", "kind, project, pods, seconds and restarts");
        Expect.Equal($"run --from 2026-12-01 --until 2026-12-08 --variant archive --name {name}", Words(pod["containers"]![0]!["args"]!), "words for the script");
        Expect.Equal("dotnet /app/fill-country.dll", Words(pod["containers"]![0]!["command"]!), "program");
        Expect.Equal(MadeUpCluster.Image, pod["containers"]![0]!["image"]!.GetValue<string>(), "image");
        var rules = spec["podFailurePolicy"]!["rules"]!.AsArray();
        Expect.Equal("Ignore FailJob", $"{rules[0]!["action"]} {rules[1]!["action"]}", "first replace a pod that OpenShift moves, and only then look at how it ended");
        Expect.Equal($"{ExitCode.NeedsDecision} {ExitCode.Stopped} {ExitCode.Refused}", Words(rules[1]!["onExitCodes"]!["values"]!), "ends that are never tried again");
        var settings = JsonNode.Parse(spec["template"]!["metadata"]!["annotations"]!["pbar6/settings"]!.GetValue<string>())!;
        Expect.Equal("tasks", settings["taskStorage"]!.GetValue<string>(), "settings that the pod reads");
        Expect.Equal("settings:/settings temporary:/tmp secret-pbar6-tasks:/secrets/pbar6-tasks secret-search:/secrets/search", string.Join(' ', pod["containers"]![0]!["volumeMounts"]!.AsArray().Select(mount => $"{mount!["name"]}:{mount["mountPath"]}")), "files of the pod");

        cluster = Running();
        await Deploy(cluster, "compare-orders diffs --last-hours 24");
        Expect.Equal("1 86400", $"{cluster.Created.Single()["spec"]!["parallelism"]} {cluster.Created.Single()["spec"]!["activeDeadlineSeconds"]}", "pods and seconds of a comparison");
        cluster = Running();
        await Deploy(cluster, "fill-country run --name old-run");
        Expect.Equal("run --name old-run", Words(cluster.Created.Single()["spec"]!["template"]!["spec"]!["containers"]![0]!["args"]!), "words that go on with a run");
        foreach (var wrong in new[] { "--pods 0", "--most-hours 0", "--pods many" }) await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster(), $"fill-country status {wrong}"));
    }

    private static async Task CompanyWishesAreInJob()
    {
        var cluster = Running();
        await Deploy(cluster, "fill-country status", company: """
            {
              "labels": { "cost-center": "17", "app.kubernetes.io/name": "never" },
              "annotations": { "team": "orders" },
              "environment": { "TZ": "UTC" },
              "trustedCertificates": true, "seccomp": false, "podFailurePolicy": false, "replacementsForDeadPods": 50,
              "resources": { "limits": { "cpu": "1" } }, "uiResources": {},
              "pod": { "imagePullSecrets": [{ "name": "pull" }], "securityContext": { "runAsUser": 1000 }, "restartPolicy": "Always" },
            }
            """);
        var (certificates, job) = (cluster.Created[0], cluster.Created[1]);
        var pod = job["spec"]!["template"]!["spec"]!;
        Expect.Equal("ConfigMap true", $"{certificates["kind"]} {certificates["metadata"]!["labels"]!["config.openshift.io/inject-trusted-cabundle"]}", "certificates of the company");
        Expect.Equal("17 pbar6 orders", $"{job["metadata"]!["labels"]!["cost-center"]} {job["metadata"]!["labels"]!["app.kubernetes.io/name"]} {job["spec"]!["template"]!["metadata"]!["annotations"]!["team"]}", "labels and notes");
        Expect.Equal("pull 1000 true Never", $"{pod["imagePullSecrets"]![0]!["name"]} {pod["securityContext"]!["runAsUser"]} {pod["securityContext"]!["runAsNonRoot"]} {pod["restartPolicy"]}", "wishes of the company next to the safe settings");
        Expect.That(pod["securityContext"]!["seccompProfile"] is null && job["spec"]!["podFailurePolicy"] is null && job["spec"]!["backoffLimit"]!.GetValue<int>() == 50, "nothing that an old cluster refuses");
        Expect.Equal("TZ=UTC PBAR6_CONFIG=/settings/settings.json SSL_CERT_FILE=/certificates/ca-bundle.crt", string.Join(' ', pod["containers"]![0]!["env"]!.AsArray().Select(variable => $"{variable!["name"]}={variable["value"]}")), "variables");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster(), "fill-country status", company: """{ "enviroment": {} }"""))).Message.Contains("company/openshift.json"), "a wrong word to be named");

        var elsewhere = await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster(), "fill-country status", settings: Settings.Replace("/secrets/search/password", "laptop-secrets/search")));
        Expect.That(elsewhere.Message.Contains("dataSources.search.passwordFile is laptop-secrets/search"), $"the setting that no pod can read, but it says: {elsewhere.Message}");
    }

    private static async Task JobWithoutStartIsPaused()
    {
        var cases = new (MadeUpCluster Cluster, string Reason)[]
        {
            (new MadeUpCluster { Trouble = "exceeded quota: pods" }, "exceeded quota: pods"),
            (new MadeUpCluster { Pods = [Read("""{ "waiting": { "reason": "ImagePullBackOff", "message": "Back-off pulling image" } }""")] }, "ImagePullBackOff: Back-off pulling image"),
            (new MadeUpCluster { Pods = [PodState.Read((JsonObject)JsonNode.Parse("""{ "metadata": { "name": "pod" }, "status": { "conditions": [{ "type": "PodScheduled", "status": "False", "message": "0/6 nodes are available" }] } }""")!)] }, "0/6 nodes are available"),
        };
        foreach (var (cluster, reason) in cases)
        {
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Deploy(cluster, "fill-country status"));
            Expect.That(problem.Message.Contains(reason) && problem.Message.Contains("Nothing was changed"), $"the reason '{reason}', but it says: {problem.Message}");
            Expect.Equal(cluster.Created.Single()["metadata"]!["name"]!.GetValue<string>(), cluster.Paused.Single(), "paused job");
            Expect.That(problem.Message.Contains("pbar paused the job") && problem.Message.Contains($"oc delete job {cluster.Paused.Single()}"), $"that the job is still there, but it says: {problem.Message}");
        }
        var old = await Expect.Throws<UserDecisionNeededException>(() => Deploy(new MadeUpCluster { Trouble = "exceeded quota: pods", CanPause = false }, "fill-country status"));
        Expect.That(old.Message.Contains("can start later by surprise"), $"a warning where a job can't be paused, but it says: {old.Message}");
        var slow = new MadeUpCluster { Pods = [Read("""{ "waiting": { "reason": "ContainerCreating" } }""")] };
        var output = await Deploy(slow, "fill-country status");
        Expect.That(slow.Paused.Count == 0 && output.Contains("still fetching the image"), $"a slow start to be left alone, but it says: {output}");
    }

    private static async Task FirstResultIsShown()
    {
        var output = await Deploy(new MadeUpCluster { Pods = [Read("""{ "running": {} }""")], Log = "2,000 of 40,000 records", MissingSecrets = ["search"] }, "fill-country run --from 2026-12-01 --until 2026-12-08");
        foreach (var part in new[] { "2,000 of 40,000 records", "no secret 'search'", "does not need this computer", "after 24 hours at the latest", "oc logs --follow job/fill-country-run-261226-041200 --namespace here", "pbar fill-country stop --on laptop --name fill-country-run-261226-041200" })
            Expect.That(output.Contains(part), $"'{part}' in the answer, but it says: {output}");
        output = await Deploy(Running(), "compare-orders watch --last-hours 24 --minutes 60 --most-hours 168");
        Expect.That(output.Contains("It goes on for 168 hours. Then OpenShift ends it.") && !output.Contains("Stop it:"), $"when a comparison ends, but it says: {output}");
        output = await Deploy(Running(), "fill-country run --from 2026-12-01 --until 2026-12-08 --full");
        Expect.That(output.Contains("pbar fill-country status --on laptop") && !output.Contains("laptop --name"), $"no name, because the small run comes first and has another one, but it says: {output}");
        foreach (var (exitCode, part) in new[] { (ExitCode.Success, "It is done."), (ExitCode.NeedsDecision, "a person decides"), (ExitCode.Stopped, "stopped it"), (ExitCode.Refused, "started nothing"), (ExitCode.Problem, "starts it again") })
        {
            var ended = new MadeUpCluster { Pods = [Read($$"""{ "terminated": { "exitCode": {{exitCode}} } }""")], Log = "the last lines" };
            output = await Deploy(ended, "compare-orders diffs --everything", expectedExitCode: exitCode);
            Expect.That(output.Contains(part) && output.Contains("the last lines") && !output.Contains("Stop it:"), $"'{part}' after exit code {exitCode}, but it says: {output}");
            Expect.Equal(exitCode == ExitCode.Problem, output.Contains("oc patch job") && output.Contains("{suspend: true}"), $"help to pause a job that OpenShift starts again, after exit code {exitCode}");
        }
        output = await Deploy(new MadeUpCluster { Pods = [Read("""{ "terminated": { "exitCode": 0 } }""")], Log = string.Join('\n', Enumerable.Range(1, 300).Select(number => $"line {number};")) }, "compare-orders diffs --everything");
        Expect.That(output.Contains("line 1;") && output.Contains("200 more lines") && output.Contains("line 300;") && !output.Contains("line 61;") && !output.Contains("line 260;"), "the beginning and the end of a long log");
    }

    private static async Task PageNeedsConfirmation()
    {
        foreach (var (isProduction, mayDelete, right) in new[] { (true, false, "prod1 YES"), (true, true, "prod1 YES DELETE"), (false, true, "DELETE"), (false, false, "") })
        {
            var questions = PersonQuestion.List("prod1", isProduction, mayDelete);
            GitLabPage.EnsureConfirmed(Read("fill-country run", right), questions);
            GitLabPage.EnsureConfirmed(Read(null, null), questions);
            foreach (var wrong in new[] { "prod1", "YES", "prod2 YES", "prod1 YES DELETE now" }.Where(text => text != right))
            {
                var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(() => GitLabPage.EnsureConfirmed(Read("fill-country run", wrong), questions)));
                Expect.That(problem.Message.Contains("PBAR_CONFIRM") && problem.Message.Contains(right), $"what to type instead of '{wrong}', but it says: {problem.Message}");
            }
        }

        static Func<string, string?> Read(string? command, string? confirmation) => name => name switch { "PBAR_COMMAND" => command, "PBAR_CONFIRM" => confirmation, _ => null };
    }

    private static async Task ProductionNeedsPersonAndMerge()
    {
        Expect.That(DeployCommand.NeedsPersonInProduction(new CommandArguments(["deploy", "fill-country", "status"])), "every deployment to need a person");
        Expect.That(!DeployCommand.NeedsPersonInProduction(new CommandArguments(["deploy", "fill-country", "run", "--link"])) && !DeployCommand.NeedsPersonInProduction(new CommandArguments(["deploy", "fill-country", "run", "--folder", "job"])), "a link and files to need nobody, because they start nothing");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(DeployCommand.NeedsPersonInProduction(new CommandArguments(["deploy", "fill-country", "run", "--folder"]))))).Message.Contains("--folder needs a value"), "no way around the person with half an option");
        var (load, production) = (Running(), Running());
        await Deploy(load, "fill-country status");
        await Deploy(production, "fill-country status", settings: Settings.Replace("{ \"taskStorage\"", "{ \"isProduction\": true, \"taskStorage\""));
        Expect.Equal("False True", $"{load.MustBeMerged} {production.MustBeMerged}", "only merged code on load and in production");

        using var folder = new TemporaryFolder();
        var script = new ScriptFolder("fill-country", Path.Combine(folder.Path, "scripts", "fill-country"));
        Directory.CreateDirectory(script.Path);
        File.WriteAllText(Path.Combine(script.Path, "Program.cs"), "first");
        foreach (var words in new[] { "init --quiet --initial-branch=fix", "add .", "-c user.name=test -c user.email=test@test commit --quiet -m first" }) await Git(folder.Path, words);
        var code = new CommittedCode(new RepositoryFolder(folder.Path), _ => null);
        Expect.Equal(12, (await code.FindCommit(script, mustBeMerged: false, CancellationToken.None)).Length, "letters of the commit");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => code.FindCommit(script, mustBeMerged: true, CancellationToken.None))).Message.Contains("Merge it first"), "a branch to be refused in production");
        await Git(folder.Path, "update-ref refs/remotes/origin/main HEAD");
        await code.FindCommit(script, mustBeMerged: true, CancellationToken.None);
        File.WriteAllText(Path.Combine(script.Path, "Program.cs"), "second");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => code.FindCommit(script, mustBeMerged: false, CancellationToken.None))).Message.Contains("Program.cs"), "a change without a commit to be named");

        CommittedCode InPipeline(string branch) => new(new RepositoryFolder(folder.Path), name => name switch { "CI_COMMIT_SHA" => "0123456789abcdef", "CI_COMMIT_BRANCH" => branch, "CI_DEFAULT_BRANCH" => "main", _ => null });
        Expect.Equal("0123456789ab", await InPipeline("main").FindCommit(script, mustBeMerged: true, CancellationToken.None), "commit in a pipeline of main");
        await Expect.Throws<UserDecisionNeededException>(() => InPipeline("fix").FindCommit(script, mustBeMerged: true, CancellationToken.None));
    }

    private static async Task PageHasCommand()
    {
        const string Query = "/-/pipelines/new?var[PBAR_COMMAND]=fix-country%20run%20--from%202026-12-01%20--until%202026-12-02&var[PBAR_PLACE]=production";
        var wish = DeployWish.Read("fix-country run --from 2026-12-01 --until 2026-12-02 --link".Split(' '), null);
        foreach (var (remote, page) in new[]
        {
            ("git@gitlab.company:team/tools/pbar6.git", "https://gitlab.company/team/tools/pbar6"), ("ssh://git@gitlab.company:2222/team/pbar6.git", "https://gitlab.company/team/pbar6"),
            ("https://gitlab.company/team/pbar6.git", "https://gitlab.company/team/pbar6"), ("https://person@gitlab.company:8443/team/pbar6", "https://gitlab.company:8443/team/pbar6"),
        }) Expect.Equal(page + Query, GitLabPage.Describe($"github\thttps://github.com/somebody/pbar6.git (fetch)\norigin\t{remote} (fetch)\norigin\t{remote} (push)", wish, "production"), $"page of {remote}");
        Expect.Equal("fix-country accept --reason \"old data\" --by or", DeployWish.Read([], "fix-country accept --reason \"old data\" --by or").Text, "words of a pipeline");

        using var folder = new TemporaryFolder();
        var cluster = new MadeUpCluster();
        await Deploy(cluster, $"fill-country run --from 2026-12-01 --until 2026-12-02 --folder {folder.Path}");
        var job = JsonNode.Parse(File.ReadAllText(Path.Combine(folder.Path, "job.json")))!;
        Expect.That(cluster.Created.Count == 0 && job["items"]![0]!["kind"]!.GetValue<string>() == "Job", "files for a pipeline, and nothing to be started");
        Expect.Equal("PBAR_SERVER=https://api.test:6443 PBAR_PROJECT=here PBAR_JOB=fill-country-run-261226-041200 PBAR_ENDS=true", string.Join(' ', File.ReadAllLines(Path.Combine(folder.Path, "job.env"))), "variables for the next job of a pipeline");
        await Deploy(cluster, $"compare-orders watch --last-hours 24 --folder {folder.Path}");
        Expect.That(File.ReadAllText(Path.Combine(folder.Path, "job.env")).Contains("PBAR_ENDS=false"), "a pipeline not to wait for a comparison that goes on");
    }

    private static MadeUpCluster Running() => new() { Pods = [Read("""{ "running": {} }""")] };

    private static PodState Read(string state) => PodState.Read((JsonObject)JsonNode.Parse($$"""{ "metadata": { "name": "pod" }, "status": { "containerStatuses": [{ "state": {{state}} }] } }""")!);

    private static string Words(JsonNode list) => string.Join(' ', list.AsArray().Select(word => word!.ToString()));

    private static async Task<string> Deploy(MadeUpCluster cluster, string words, string? company = null, string settings = Settings, int expectedExitCode = ExitCode.Success)
    {
        using var folder = new TemporaryFolder();
        foreach (var name in new[] { "fill-country", "compare-orders" })
        {
            Directory.CreateDirectory(Path.Combine(folder.Path, "scripts", name));
            File.WriteAllText(Path.Combine(folder.Path, "scripts", name, $"{name}.csproj"), "<Project />");
        }
        Directory.CreateDirectory(Path.Combine(folder.Path, "company"));
        if (company is not null) File.WriteAllText(Path.Combine(folder.Path, "company", "openshift.json"), company);
        var (repository, output, json) = (new RepositoryFolder(folder.Path), new RecordedOutput(), (JsonObject)JsonNode.Parse(settings)!);
        json["openShift"] = new JsonObject { ["server"] = "https://api.test:6443", ["project"] = "here" };
        var loaded = new LoadedSettings(System.Text.Json.JsonSerializer.Deserialize<PlatformSettings>(json, SettingsFiles.Format)!, json, []);
        var command = new DeployCommand(repository, new ScriptCatalog(repository), loaded, cluster, cluster, new FirstResult(cluster, output, TimeSpan.Zero), new CommandArguments(["deploy", .. words.Split(' ', StringSplitOptions.RemoveEmptyEntries)]), output, new FixedClock(new DateTimeOffset(2026, 12, 26, 4, 12, 0, TimeSpan.Zero)));
        Expect.Equal(expectedExitCode, await command.Execute(CancellationToken.None), $"exit code of 'deploy {words}'");
        return string.Join('\n', output.Lines);
    }

    private static async Task Git(string folder, string words)
    {
        var answer = await ExternalProgram.Run(new ProcessStartInfo("git", words) { WorkingDirectory = folder }, null, CancellationToken.None);
        Expect.Equal(0, answer.ExitCode, $"exit code of 'git {words}', which says '{answer.Problem}'");
    }
}
