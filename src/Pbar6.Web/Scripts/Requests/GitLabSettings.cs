using Pbar6.Core.Problems;

namespace Pbar6.Web.Scripts.Requests;

public sealed record GitLabSettings(Uri Server, string Project, string TokenFile)
{
    public static GitLabSettings? Read(Func<string, string?> find)
    {
        var address = find("PBAR6_UI_GITLAB");
        var project = find("PBAR6_UI_GITLAB_PROJECT");
        var tokenFile = find("PBAR6_UI_GITLAB_TOKEN_FILE");
        if (string.IsNullOrEmpty(address) && string.IsNullOrEmpty(project)) return null;
        if (string.IsNullOrEmpty(project) || string.IsNullOrEmpty(tokenFile) || !Uri.TryCreate(address?.TrimEnd('/') + "/", UriKind.Absolute, out var server) || server.Scheme is not ("http" or "https"))
            throw new UserDecisionNeededException("For merge requests, set PBAR6_UI_GITLAB to the address of GitLab, PBAR6_UI_GITLAB_PROJECT to the project such as gateway/pbar6, and PBAR6_UI_GITLAB_TOKEN_FILE to the file with its token.");
        return new GitLabSettings(server, project.Trim('/'), tokenFile);
    }
}
