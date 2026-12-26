using Pbar6.Core.Problems;

namespace Pbar6.Tool.Deploying;

public static class GitLabPage
{
    public const string CommandVariable = "PBAR_COMMAND";
    public const string PlaceVariable = "PBAR_PLACE";

    public static string Describe(string remotes, DeployWish wish, string place) =>
        $"{FindProject(remotes)}/-/pipelines/new?var[{CommandVariable}]={Uri.EscapeDataString(wish.Text)}&var[{PlaceVariable}]={Uri.EscapeDataString(place)}";

    private static string FindProject(string remotes)
    {
        var address = remotes.Split('\n').Select(line => line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length > 1).Select(words => words[1]).FirstOrDefault(address => !address.Contains("github.com", StringComparison.OrdinalIgnoreCase))
            ?? throw new UserDecisionNeededException("This folder has no remote in GitLab, so there is no page to show. 'git remote -v' lists them.");
        if (!address.Contains("://", StringComparison.Ordinal)) address = "ssh://" + address.Replace(':', '/');
        var parts = new Uri(address);
        var path = parts.AbsolutePath.EndsWith(".git", StringComparison.Ordinal) ? parts.AbsolutePath[..^4] : parts.AbsolutePath.TrimEnd('/');
        return $"{(parts.Scheme.StartsWith("http", StringComparison.Ordinal) ? parts.GetLeftPart(UriPartial.Scheme) : "https://")}{parts.Host}{(parts.Scheme.StartsWith("http", StringComparison.Ordinal) && !parts.IsDefaultPort ? $":{parts.Port}" : "")}{path}";
    }
}
