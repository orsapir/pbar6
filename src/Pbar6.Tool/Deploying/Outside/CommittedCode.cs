using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Deploying.Outside;

public sealed class CommittedCode(RepositoryFolder repository, Func<string, string?> readVariable)
{
    private const int LettersOfCommit = 12;

    private static readonly string[] CodeOfEveryImage = ["src", "config", "company/company.props", "Directory.Build.props", "Directory.Build.targets"];
    private static readonly string[] MainBranches = ["/main", "/master"];

    public async Task<string> FindCommit(ScriptFolder script, bool mustBeMerged, CancellationToken cancellation)
    {
        var commit = readVariable("CI_COMMIT_SHA");
        var isPipeline = !string.IsNullOrEmpty(commit);
        if (!isPipeline) await EnsureIsCommitted(script, cancellation);
        if (mustBeMerged && !(isPipeline ? readVariable("CI_COMMIT_BRANCH") == readVariable("CI_DEFAULT_BRANCH") : await IsMerged(cancellation)))
            throw new UserDecisionNeededException("In production, OpenShift only runs what was merged into the main branch. Merge it first. Then take the main branch, and start the same command again. Nothing was started.");
        return (isPipeline ? commit! : await Git(cancellation, "rev-parse", "HEAD"))[..LettersOfCommit];
    }

    private async Task EnsureIsCommitted(ScriptFolder script, CancellationToken cancellation)
    {
        var changed = await Git(cancellation, ["status", "--porcelain", "--", Path.GetRelativePath(repository.Path, script.Path), .. CodeOfEveryImage]);
        if (changed.Length > 0) throw new UserDecisionNeededException($"Commit this first, because OpenShift gets exactly what is in Git. So everybody can see later what ran. Nothing was started.\n{changed}");
    }

    private async Task<bool> IsMerged(CancellationToken cancellation) =>
        (await Git(cancellation, "branch", "--remotes", "--contains", "HEAD", "--format=%(refname:short)")).Split('\n').Any(branch => MainBranches.Any(branch.Trim().EndsWith));

    private async Task<string> Git(CancellationToken cancellation, params string[] arguments)
    {
        var answer = await ExternalProgram.Run(new ProcessStartInfo("git", arguments) { WorkingDirectory = repository.Path }, null, cancellation);
        return answer.ExitCode == 0 ? answer.Output : throw new UserDecisionNeededException($"'git {arguments[0]}' did not work, so nothing was started. {answer.Problem}");
    }
}
