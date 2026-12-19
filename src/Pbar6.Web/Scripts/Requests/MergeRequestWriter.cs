using System.Net;
using System.Net.Http.Json;
using Pbar6.Core.Problems;
using Pbar6.Web.Hosting;
using Pbar6.Web.Scripts.Drafts;

namespace Pbar6.Web.Scripts.Requests;

public sealed class MergeRequestWriter(WebSettings settings, DraftWriter drafts, TimeProvider clock)
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    public async Task<MergeRequest> Open(Draft draft, string person, CancellationToken cancellation)
    {
        var gitLab = settings.GitLab ?? throw new UserDecisionNeededException("These pages do not know your GitLab. Download the script instead.");
        drafts.EnsureCanBeAdded(draft);
        using var http = Connect(gitLab);
        var project = $"api/v4/projects/{Uri.EscapeDataString(gitLab.Project)}";
        var target = ReadText(await Send(http, HttpMethod.Get, project, null, cancellation), "default_branch");
        var branch = $"pbar6/{draft.Name}-{clock.GetUtcNow():yyyyMMdd-HHmmss}";
        var title = $"Add the script {draft.Name}";
        await Send(http, HttpMethod.Post, $"{project}/repository/commits", new
        {
            branch,
            start_branch = target,
            commit_message = $"{title}\n\nCreated on the pages of pbar6 by {person}.",
            actions = draft.Files.Select(file => new { action = "create", file_path = DraftWriter.DescribePath(draft, file), content = file.Content.ReplaceLineEndings("\n") }),
        }, cancellation);
        var request = await Send(http, HttpMethod.Post, $"{project}/merge_requests", new
        {
            source_branch = branch,
            target_branch = target,
            title,
            description = $"Created on the pages of pbar6 by {person}.\n\nBefore the merge:\n\n- [ ] `pbar check` is green\n- [ ] `pbar {draft.Name} rehearse` shows the right values\n- [ ] Somebody else has read the rule of each field",
            remove_source_branch = true,
        }, cancellation);
        return new MergeRequest(ReadText(request, "web_url"));
    }

    private static HttpClient Connect(GitLabSettings gitLab)
    {
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = gitLab.Server, Timeout = LongestWait };
        http.DefaultRequestHeaders.Add("PRIVATE-TOKEN", File.ReadAllText(gitLab.TokenFile).Trim());
        return http;
    }

    private static async Task<JsonNode?> Send(HttpClient http, HttpMethod method, string path, object? body, CancellationToken cancellation)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
            using var response = await http.SendAsync(request, cancellation);
            var text = await response.Content.ReadAsStringAsync(cancellation);
            return response.IsSuccessStatusCode ? JsonNode.Parse(text) : throw new UserDecisionNeededException(Explain(response.StatusCode, text));
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or TaskCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new UserDecisionNeededException($"GitLab does not answer as expected: {problem.Message} Download the script instead.");
        }
    }

    private static string Explain(HttpStatusCode status, string text) => status switch
    {
        HttpStatusCode.Unauthorized => "GitLab refuses the token of these pages. Perhaps it has expired. Download the script instead, and tell the person who runs pbar6.",
        HttpStatusCode.Forbidden or HttpStatusCode.NotFound => "The token of these pages may not add a branch to the GitLab project, or the project has another name. Download the script instead, and tell the person who runs pbar6.",
        _ => $"GitLab answered with {(int)status}: {text[..Math.Min(text.Length, 300)]}",
    };

    private static string ReadText(JsonNode? answer, string name) => answer?[name]?.GetValue<string>() ?? throw new UserDecisionNeededException($"The answer of GitLab has no '{name}'. Download the script instead.");
}
