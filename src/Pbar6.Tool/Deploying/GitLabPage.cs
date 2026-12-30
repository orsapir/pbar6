using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Permitting;

namespace Pbar6.Tool.Deploying;

public static class GitLabPage
{
    public const string CommandVariable = "PBAR_COMMAND";
    public const string PlaceVariable = "PBAR_PLACE";
    public const string ConfirmVariable = "PBAR_CONFIRM";

    public static string Describe(string remotes, DeployWish wish, string place) =>
        $"{FindProject(remotes)}/-/pipelines/new?var[{CommandVariable}]={Uri.EscapeDataString(wish.Text)}&var[{PlaceVariable}]={Uri.EscapeDataString(place)}";

    public static string ListAnswers(IReadOnlyList<PersonQuestion> questions) => string.Join(' ', questions.Select(question => question.Answer));

    public static void EnsureConfirmed(Func<string, string?> readVariable, IReadOnlyList<PersonQuestion> questions)
    {
        if (string.IsNullOrEmpty(readVariable(CommandVariable)) || (readVariable(ConfirmVariable) ?? "").Trim() == ListAnswers(questions)) return;
        throw new UserDecisionNeededException(questions.Count == 0
            ? $"{ConfirmVariable} is only for production and for deleting. Leave it empty here. Nothing was started."
            : $"A person has to confirm this. Open the page again, and type this into {ConfirmVariable}: {ListAnswers(questions)}\nNothing was started.");
    }

    private static string FindProject(string remotes)
    {
        var address = remotes.Split('\n').Select(line => line.Replace('\t', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length > 1).Select(words => words[1]).FirstOrDefault(address => !address.Contains("github.com", StringComparison.OrdinalIgnoreCase))
            ?? throw new UserDecisionNeededException("This folder has no remote in GitLab, so there is no page to show. 'git remote -v' lists them.");
        if (!address.Contains("://", StringComparison.Ordinal)) address = "ssh://" + address.Replace(':', '/');
        var parts = new Uri(address);
        var path = parts.AbsolutePath.EndsWith(".git", StringComparison.Ordinal) ? parts.AbsolutePath[..^4] : parts.AbsolutePath.TrimEnd('/');
        return $"{(parts.Scheme.StartsWith("http", StringComparison.Ordinal) ? parts.GetLeftPart(UriPartial.Scheme) : "https://")}{parts.Host}{(parts.Scheme.StartsWith("http", StringComparison.Ordinal) && !parts.IsDefaultPort ? $":{parts.Port}" : "")}{path}";
    }
}
