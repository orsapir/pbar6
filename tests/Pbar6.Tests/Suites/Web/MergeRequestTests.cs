using Pbar6.Core.Problems;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Web;
using Pbar6.Web.Scripts.Requests;

namespace Pbar6.Tests.Suites.Web;

public static class MergeRequestTests
{
    private const string Project = "/api/v4/projects/gateway%2Fpbar6";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a new script becomes a merge request with its files and its creator", ScriptBecomesRequest),
        new("a merge request that can't be opened says what to do", ProblemsAreExplained),
        new("the settings of GitLab are complete or refused", SettingsAreComplete),
    ];

    private static async Task ScriptBecomesRequest()
    {
        await using var gitLab = await GitLabStandIn.Start();
        await using var pages = await TestPages.Open(isDeployed: true, person: "Dana", gitLab: gitLab.Settings);
        var session = (await pages.Send(HttpMethod.Get, "api/session")).Body!;
        Expect.That(session["opensRequests"]!.GetValue<bool>() && !session.ToJsonString().Contains("token"), "the pages to know that they can, but not the token");
        var answer = (await pages.Send(HttpMethod.Post, "api/drafts/request", Draft("orders-new"))).Body!;
        Expect.That(answer["address"]!.GetValue<string>().EndsWith("/merge_requests/7", StringComparison.Ordinal), "the address of the merge request");
        Expect.Equal($"{Project}, {Project}/repository/commits, {Project}/merge_requests", string.Join(", ", gitLab.Requests.Select(request => request.Path)), "requests");
        var commit = gitLab.Requests[1].Body!;
        var request = gitLab.Requests[2].Body!;
        Expect.Equal("create scripts/orders-new/Program.cs a\nb", $"{commit["actions"]![0]!["action"]} {commit["actions"]![0]!["file_path"]} {commit["actions"]![0]!["content"]}", "file");
        Expect.Equal("main", commit["start_branch"]!.GetValue<string>(), "start of the branch");
        Expect.That(commit["branch"]!.GetValue<string>().StartsWith("pbar6/orders-new-", StringComparison.Ordinal) && commit["branch"]!.GetValue<string>() == request["source_branch"]!.GetValue<string>(), "a branch of its own");
        Expect.That(commit["commit_message"]!.GetValue<string>().Contains("Dana") && request["description"]!.GetValue<string>().Contains("Dana"), "the creator to be named");
    }

    private static async Task ProblemsAreExplained()
    {
        await using var gitLab = await GitLabStandIn.Start();
        await using (var pages = await TestPages.Open(isDeployed: true, gitLab: gitLab.Settings))
        {
            Expect.That((await Ask(pages, "orders-old")).Contains("exists already"), "a known script to be refused");
            Expect.That((await Ask(pages, "orders-new", "../evil.cs")).Contains("can't be used"), "a file outside of the script to be refused");
            Expect.Equal(0, gitLab.Requests.Count, "requests for a refused script");
            gitLab.RefusesToken = true;
            Expect.That((await Ask(pages, "orders-new")).Contains("refuses the token"), "an expired token to be explained");
        }
        await using (var pages = await TestPages.Open(isDeployed: true))
            Expect.That((await Ask(pages, "orders-new")).Contains("do not know your GitLab"), "pages without GitLab to say so");
        await using (var pages = await TestPages.Open(isDeployed: true, gitLab: gitLab.Settings with { Server = new Uri("http://localhost:9/") }))
            Expect.That((await Ask(pages, "orders-new")).Contains("Download the script instead"), "a GitLab that is away to be explained");
    }

    private static Task SettingsAreComplete()
    {
        Expect.That(GitLabSettings.Read(_ => null) is null, "no GitLab without settings");
        var values = new Dictionary<string, string> { ["PBAR6_UI_GITLAB"] = "https://gitlab.test/code", ["PBAR6_UI_GITLAB_PROJECT"] = "/gateway/pbar6/", ["PBAR6_UI_GITLAB_TOKEN_FILE"] = "/gitlab/token" };
        var settings = GitLabSettings.Read(values.GetValueOrDefault)!;
        Expect.Equal("https://gitlab.test/code/ gateway/pbar6", $"{settings.Server} {settings.Project}", "settings");
        foreach (var name in values.Keys)
        {
            try { GitLabSettings.Read(asked => asked == name ? null : values.GetValueOrDefault(asked)); }
            catch (UserDecisionNeededException) { continue; }
            throw new TestFailedException($"settings without {name} have to be refused");
        }
        return Task.CompletedTask;
    }

    private static Task<string> Ask(TestPages pages, string script, string file = "Program.cs") => pages.FindProblem(HttpMethod.Post, "api/drafts/request", Draft(script, file));

    private static object Draft(string script, string file = "Program.cs") => new { name = script, files = new[] { new { name = file, content = "a\r\nb" } } };
}
